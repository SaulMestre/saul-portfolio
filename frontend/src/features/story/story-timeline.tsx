"use client";

import { useEffect, useState, type KeyboardEvent } from "react";
import { Button } from "../../components/ui/button";
import { messages, type Locale } from "../../localization/messages";
import {
  arriveAt,
  completeLeg,
  initialJourney,
  isWalking,
  selectMilestone,
  type Journey,
} from "./journey";
import {
  groupByPeriod,
  isExampleStory,
  localizeMilestones,
  storyMilestones,
  type LocalizedMilestone,
} from "./story-milestones";
import { StoryScene } from "./story-scene";

function prefersReducedMotion() {
  return window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

function useJourney(milestoneCount: number) {
  const [journey, setJourney] = useState<Journey>(initialJourney);

  useEffect(() => {
    if (!isWalking(journey)) return;
    const arrival = setTimeout(() => setJourney(completeLeg), journey.legDurationMs);
    return () => clearTimeout(arrival);
    // Changing only the target must not restart the leg already under way.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [journey.reached, journey.heading]);

  function goTo(requested: number) {
    const target = Math.min(Math.max(requested, 0), milestoneCount - 1);
    const reducedMotion = prefersReducedMotion();
    setJourney((current) =>
      reducedMotion ? arriveAt(current, target) : selectMilestone(current, target),
    );
  }

  return { journey, goTo };
}

function MilestoneText({ milestone }: { milestone: LocalizedMilestone }) {
  return (
    <>
      <p className="story-period">{milestone.period}</p>
      <h3 className="text-xl font-semibold">{milestone.title}</h3>
      <p className="mt-2 text-ink-muted">{milestone.description}</p>
    </>
  );
}

export function StoryTimeline({ locale }: { locale: Locale }) {
  const copy = messages[locale];
  const milestones = localizeMilestones(storyMilestones, locale);
  const { journey, goTo } = useJourney(milestones.length);
  const selected = milestones[journey.target];
  const isFirst = journey.target === 0;
  const isLast = journey.target === milestones.length - 1;

  function handleKeyDown(event: KeyboardEvent) {
    const destinations: Record<string, number> = {
      ArrowRight: journey.target + 1,
      ArrowLeft: journey.target - 1,
      Home: 0,
      End: milestones.length - 1,
    };
    if (!(event.key in destinations) || event.altKey || event.ctrlKey || event.metaKey) return;
    event.preventDefault();
    goTo(destinations[event.key]);
  }

  return (
    <section id="story" aria-labelledby="story-heading">
      <div className="flex flex-wrap items-center gap-3">
        <h2 id="story-heading" className="text-3xl font-semibold">
          {copy.storyHeading}
        </h2>
        {isExampleStory && <span className="portfolio-status">{copy.storyExampleLabel}</span>}
      </div>
      <p className="mt-3 text-ink-muted">{copy.storyDescription}</p>
      <div className="story-frame">
        <StoryScene
          journey={journey}
          milestones={milestones}
          onSwipe={(direction) => goTo(journey.target + direction)}
        />
        <div className="story-panel">
          <div className="story-card" aria-live="polite" aria-atomic="true">
            <MilestoneText milestone={selected} />
          </div>
          <div
            role="group"
            aria-label={copy.storyControlsLabel}
            className="story-controls"
            onKeyDown={handleKeyDown}
          >
            <Button
              variant="outline"
              aria-disabled={isFirst}
              onClick={() => goTo(journey.target - 1)}
            >
              <span aria-hidden="true">←</span> {copy.storyPrevious}
            </Button>
            <Button aria-disabled={isLast} onClick={() => goTo(journey.target + 1)}>
              {copy.storyNext} <span aria-hidden="true">→</span>
            </Button>
            <ol className="story-periods">
              {groupByPeriod(milestones).map((group) => (
                <li key={group.milestones[0].id}>
                  <span aria-hidden="true">{group.period}</span>
                  <span className="story-dots">
                    {group.milestones.map((milestone) => (
                      <button
                        key={milestone.id}
                        type="button"
                        className="story-dot"
                        aria-label={`${milestone.period}: ${milestone.title}`}
                        aria-current={milestone.index === journey.target ? "step" : undefined}
                        data-passed={milestone.index < journey.target}
                        onClick={() => goTo(milestone.index)}
                      />
                    ))}
                  </span>
                </li>
              ))}
            </ol>
          </div>
        </div>
      </div>
      <details className="story-list">
        <summary>{copy.storyListLabel}</summary>
        <ol>
          {milestones.map((milestone) => (
            <li key={milestone.id}>
              <MilestoneText milestone={milestone} />
            </li>
          ))}
        </ol>
      </details>
    </section>
  );
}
