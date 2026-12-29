import {
  conversationStreamType,
  readConversationStream,
  type ConversationStreamFrame,
} from "../../../features/conversation/conversation-stream";
import { problemBody } from "./conversation-problem";

export function isTimeout(error: unknown): boolean {
  return (
    typeof error === "object" && error !== null && "name" in error && error.name === "TimeoutError"
  );
}

function encodeFrame(frame: ConversationStreamFrame): Uint8Array {
  const { event, ...content } = frame;
  const data =
    event === "failure"
      ? { sequence: frame.sequence, ...problemBody(frame.failure, frame.details) }
      : content;
  return new TextEncoder().encode(`event: ${event}\ndata: ${JSON.stringify(data)}\n\n`);
}

// Every frame is validated and written again as it arrives, so nothing unchecked reaches the browser.
export function relayStream(body: ReadableStream<Uint8Array>, upstream: AbortController): Response {
  const frames = readConversationStream(body);
  let sequence = 0;
  const relayed = new ReadableStream<Uint8Array>({
    async pull(controller) {
      try {
        const { done, value } = await frames.next();
        if (done) {
          controller.close();
          return;
        }
        sequence = value.sequence;
        controller.enqueue(encodeFrame(value));
      } catch (error: unknown) {
        // Without a terminal frame the browser reports an interruption; only a deadline is known here.
        if (isTimeout(error)) {
          controller.enqueue(
            encodeFrame({
              event: "failure",
              sequence: sequence + 1,
              failure: "timeout",
              details: { failureCategory: "timeout" },
            }),
          );
        }
        controller.close();
      }
    },
    cancel() {
      upstream.abort();
    },
  });
  return new Response(relayed, {
    headers: {
      "Content-Type": conversationStreamType,
      "Cache-Control": "no-store, no-transform",
      "X-Accel-Buffering": "no",
    },
  });
}
