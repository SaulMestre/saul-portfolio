import { Card } from "../../components/ui/card";
import { messages, type Locale } from "../../localization/messages";
import { FeaturedProjects } from "../projects/featured-projects";
import type { FeaturedProject } from "../projects/project-card";
import { StoryTimeline } from "../story/story-timeline";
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
      <StoryTimeline locale={locale} />
    </div>
  );
}
