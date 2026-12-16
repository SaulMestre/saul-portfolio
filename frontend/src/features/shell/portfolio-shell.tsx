import { Card } from "../../components/ui/card";
import { messages, type Locale } from "../../localization/messages";
import { FeaturedProjects } from "../projects/featured-projects";
import type { FeaturedProject } from "../projects/project-card";
import { PortfolioHero } from "./portfolio-hero";
import { QuestionEntry } from "./question-entry";

export function PortfolioShell({
  locale,
  projects,
}: {
  locale: Locale;
  projects: readonly FeaturedProject[] | null;
}) {
  const copy = messages[locale];
  return (
    <div className="portfolio-home">
      <PortfolioHero locale={locale} />
      <QuestionEntry locale={locale} />
      <FeaturedProjects locale={locale} projects={projects} />
      <div className="grid gap-5 md:grid-cols-2">
        <section aria-labelledby="ai-heading">
          <Card>
            <h2 id="ai-heading" className="text-2xl font-semibold">
              {copy.aiHeading}
            </h2>
            <p className="mt-3 text-ink-muted">{copy.aiDescription}</p>
            <ul className="mt-5 flex flex-wrap gap-2" role="list">
              <li className="portfolio-status">{copy.aiChatGptStatus}</li>
              <li className="portfolio-status">{copy.aiClaudeStatus}</li>
            </ul>
          </Card>
        </section>
        <section id="story" aria-labelledby="story-heading">
          <Card>
            <h2 id="story-heading" className="text-2xl font-semibold">
              {copy.storyHeading}
            </h2>
            <div className="journey-preview" aria-hidden="true">
              <span>○</span>
              <span>◇</span>
              <span>⌘</span>
              <span>✦</span>
            </div>
            <p className="text-ink-muted">{copy.storyDescription}</p>
          </Card>
        </section>
      </div>
    </div>
  );
}
