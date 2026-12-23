export type Journey = {
  /** Milestone where the character last stopped. */
  reached: number;
  /** Milestone at the end of the current leg; equals `reached` when idle. */
  heading: number;
  /** Milestone selected by the visitor. */
  target: number;
  facing: "forward" | "backward";
  legDurationMs: number;
};

const singleLegDurationMs = 1500;
const passingLegDurationMs = 750;

export const initialJourney: Journey = {
  reached: 0,
  heading: 0,
  target: 0,
  facing: "forward",
  legDurationMs: 0,
};

export function isWalking(journey: Journey) {
  return journey.reached !== journey.heading;
}

function startNextLeg(journey: Journey): Journey {
  const distance = journey.target - journey.reached;
  if (distance === 0) return journey;
  return {
    ...journey,
    heading: journey.reached + Math.sign(distance),
    facing: distance > 0 ? "forward" : "backward",
    legDurationMs: Math.abs(distance) === 1 ? singleLegDurationMs : passingLegDurationMs,
  };
}

/** A leg already under way always finishes, so the character never slides or jumps. */
export function selectMilestone(journey: Journey, target: number): Journey {
  const redirected = { ...journey, target };
  return isWalking(journey) ? redirected : startNextLeg(redirected);
}

export function completeLeg(journey: Journey): Journey {
  return startNextLeg({ ...journey, reached: journey.heading });
}

/** Reduced-motion alternative: arrive without walking. */
export function arriveAt(journey: Journey, target: number): Journey {
  return { ...journey, reached: target, heading: target, target, legDurationMs: 0 };
}
