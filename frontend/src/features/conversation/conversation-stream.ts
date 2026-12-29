import {
  conversationFailureDetails,
  conversationFailureFromProblem,
  conversationStages,
  parseConversationResponse,
  type ConversationFailure,
  type ConversationFailureDetails,
  type ConversationResponse,
  type ConversationStage,
} from "./conversation-schema";

export const conversationStreamType = "text/event-stream";

const maximumFrameCharacters = 64 * 1024;

export type ConversationStreamFrame =
  | { event: "progress"; sequence: number; stage: ConversationStage }
  | { event: "result"; sequence: number; response: ConversationResponse }
  | {
      event: "failure";
      sequence: number;
      failure: ConversationFailure;
      details: ConversationFailureDetails;
    };

/**
 * Yields validated frames and stops after the terminal one. An invalid, oversized or out-of-order frame ends the
 * stream without a terminal frame, which callers must report as an interruption and never resend on their own.
 */
export async function* readConversationStream(
  body: ReadableStream<Uint8Array>,
): AsyncGenerator<ConversationStreamFrame, void, undefined> {
  const reader = body.getReader();
  const decoder = new TextDecoder();
  let buffer = "";
  let sequence = 0;
  let lastStage = -1;
  try {
    while (true) {
      const { done, value } = await reader.read();
      if (done) return;
      buffer += decoder.decode(value, { stream: true });
      let end = buffer.indexOf("\n\n");
      while (end >= 0 && end <= maximumFrameCharacters) {
        const frame = parseFrame(buffer.slice(0, end), sequence + 1);
        buffer = buffer.slice(end + 2);
        if (!frame) return;
        if (frame.event === "progress") {
          const stage = conversationStages.indexOf(frame.stage);
          if (stage <= lastStage) return;
          lastStage = stage;
        }
        sequence = frame.sequence;
        yield frame;
        if (frame.event !== "progress") return;
        end = buffer.indexOf("\n\n");
      }
      if (buffer.length > maximumFrameCharacters) return;
    }
  } finally {
    await reader.cancel().catch(() => undefined);
  }
}

function parseFrame(text: string, sequence: number): ConversationStreamFrame | null {
  const match = /^event: (progress|result|failure)\ndata: (.+)$/.exec(text);
  if (!match) return null;
  const data = parseObject(match[2]);
  if (data?.sequence !== sequence) return null;
  if (match[1] === "progress") {
    const stage = conversationStages.find((value) => value === data.stage);
    return stage ? { event: "progress", sequence, stage } : null;
  }
  if (match[1] === "result") {
    const response = parseConversationResponse(data.response, 2);
    return response && { event: "result", sequence, response };
  }
  return {
    event: "failure",
    sequence,
    failure: conversationFailureFromProblem(data) ?? "unavailable",
    details: conversationFailureDetails(data),
  };
}

function parseObject(text: string): Record<string, unknown> | null {
  try {
    const value: unknown = JSON.parse(text);
    return typeof value === "object" && value !== null ? (value as Record<string, unknown>) : null;
  } catch (error: unknown) {
    if (!(error instanceof SyntaxError)) throw error;
    return null;
  }
}
