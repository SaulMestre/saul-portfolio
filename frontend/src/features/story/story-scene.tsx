import { useRef, type CSSProperties, type TouchEvent } from "react";
import { isWalking, type Journey } from "./journey";
import { StoryCharacter } from "./story-character";
import type { LocalizedMilestone } from "./story-milestones";
import { StoryProp } from "./story-prop";

const minimumSwipePx = 40;

/** Presentation only: the milestone card and list carry the same information. */
export function StoryScene({
  journey,
  milestones,
  onSwipe,
}: {
  journey: Journey;
  milestones: readonly LocalizedMilestone[];
  onSwipe: (direction: 1 | -1) => void;
}) {
  const swipeStart = useRef<number | null>(null);
  const stage = milestones[journey.reached].stage;
  const passesThrough = journey.target !== journey.heading;
  const sceneStyle = {
    "--story-count": milestones.length,
    "--story-position": journey.heading,
    "--story-leg": `${journey.legDurationMs}ms`,
    "--story-ease": passesThrough ? "linear" : "cubic-bezier(0.35, 0, 0.65, 1)",
  } as CSSProperties;

  function finishSwipe(event: TouchEvent) {
    if (swipeStart.current === null) return;
    const distance = event.changedTouches[0].clientX - swipeStart.current;
    swipeStart.current = null;
    if (Math.abs(distance) >= minimumSwipePx) onSwipe(distance < 0 ? 1 : -1);
  }

  return (
    <div
      className="story-stage"
      data-testid="story-scene"
      aria-hidden="true"
      onTouchStart={(event) => {
        swipeStart.current = event.changedTouches[0].clientX;
      }}
      onTouchEnd={finishSwipe}
      onTouchCancel={() => {
        swipeStart.current = null;
      }}
    >
      <div
        className="story-scene"
        style={sceneStyle}
        data-walking={isWalking(journey)}
        data-facing={journey.facing}
      >
        <div className="story-sun" />
        <div className="story-hills story-hills-far" />
        <div className="story-hills story-hills-near" />
        <div className="story-world">
          <div className="story-ground" />
          {milestones.map((milestone) => (
            <div
              key={milestone.id}
              className="story-stop"
              data-reached={milestone.index <= journey.reached}
              style={{ "--story-index": milestone.index } as CSSProperties}
            >
              <StoryProp prop={milestone.prop} />
              <span className="story-stop-dot" />
              <span className="story-stop-period">{milestone.period}</span>
            </div>
          ))}
          <div className="story-traveller">
            <div
              key={stage}
              className="story-growth"
              data-journey-started={journey.legDurationMs > 0}
            >
              <StoryCharacter stage={stage} />
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
