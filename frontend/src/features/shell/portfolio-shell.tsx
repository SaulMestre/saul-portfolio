import { messages, type Locale } from "../../localization/messages";
import { FeaturedProjects } from "../projects/featured-projects";
import { QuestionEntry } from "./question-entry";

export function PortfolioShell({ locale }: { locale: Locale }) {
  return (
    <div className="mx-auto max-w-3xl space-y-16">
      <section aria-labelledby="portfolio-home-heading">
        <h1 id="portfolio-home-heading" className="mb-8 text-center text-4xl font-bold sm:text-5xl">
          {messages[locale].homeHeading}
        </h1>
        <QuestionEntry locale={locale} />
      </section>
      <FeaturedProjects locale={locale} projects={[]} />
    </div>
  );
}
