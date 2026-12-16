import { messages, type Locale } from "../../localization/messages";
import { ActionLink } from "../ui/action-link";
import { ThemeSelector } from "../theme/theme-selector";
import { Container } from "./container";

export function SiteHeader({
  locale,
  portfolioHome = false,
}: {
  locale: Locale;
  portfolioHome?: boolean;
}) {
  const copy = messages[locale];
  const alternateLocale = locale === "es" ? "en" : "es";

  return (
    <header className="border-b border-divider">
      <Container>
        <div className="flex flex-wrap items-center justify-between gap-4 py-4">
          {portfolioHome ? (
            <span className="text-xl font-bold tracking-tight">
              saül<span className="text-accent">.</span>mestre
            </span>
          ) : (
            <span className="text-lg font-semibold">Saül Portfolio</span>
          )}
          <div className="flex flex-wrap items-center gap-3">
            <nav className="flex flex-wrap gap-1" aria-label={copy.navigationLabel}>
              <ActionLink href={`/${locale}`} variant="ghost" aria-current="page">
                {copy.home}
              </ActionLink>
              {portfolioHome && (
                <>
                  <ActionLink href="#projects" variant="ghost" documentNavigation>
                    {copy.projectsNavigation}
                  </ActionLink>
                  <ActionLink href="#story" variant="ghost" documentNavigation>
                    {copy.storyHeading}
                  </ActionLink>
                </>
              )}
            </nav>
            <nav aria-label={copy.languageLabel}>
              <ActionLink
                variant="outline"
                documentNavigation
                href={`/${alternateLocale}`}
                hrefLang={alternateLocale}
                lang={alternateLocale}
              >
                {copy.alternateLanguage}
              </ActionLink>
            </nav>
            <ThemeSelector locale={locale} />
          </div>
        </div>
      </Container>
    </header>
  );
}
