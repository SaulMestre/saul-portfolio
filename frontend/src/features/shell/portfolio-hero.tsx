import { ActionLink } from "../../components/ui/action-link";
import { messages, type Locale } from "../../localization/messages";
import { DeveloperIllustration } from "./developer-illustration";

export function PortfolioHero({ locale }: { locale: Locale }) {
  const copy = messages[locale];
  return (
    <section className="portfolio-hero" aria-labelledby="portfolio-home-heading">
      <div className="min-w-0">
        <h1 id="portfolio-home-heading" className="portfolio-hero-heading">
          {copy.heroGreeting} <span className="block text-accent">{copy.heroStatement}</span>
        </h1>
        <p className="mt-5 max-w-xl text-lg text-ink-muted">{copy.heroDescription}</p>
        <div className="mt-7 flex flex-wrap gap-3">
          <ActionLink href="#ask" documentNavigation size="lg">
            {copy.homeHeading}
          </ActionLink>
          <ActionLink href="#projects" documentNavigation variant="outline" size="lg">
            {copy.exploreProjects}
          </ActionLink>
        </div>
      </div>
      <DeveloperIllustration />
    </section>
  );
}
