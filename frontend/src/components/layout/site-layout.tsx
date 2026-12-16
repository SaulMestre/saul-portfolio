import type { ReactNode } from "react";
import { messages, type Locale } from "../../localization/messages";
import { Container } from "./container";
import { SiteFooter } from "./site-footer";
import { SiteHeader } from "./site-header";

export function SiteLayout({
  locale,
  children,
  portfolioHome = false,
}: {
  locale: Locale;
  children: ReactNode;
  portfolioHome?: boolean;
}) {
  return (
    <div className="flex min-h-screen flex-col">
      <a className="ui-skip-link" href="#main">
        {messages[locale].skipLink}
      </a>
      <SiteHeader locale={locale} portfolioHome={portfolioHome} />
      <main
        id="main"
        tabIndex={-1}
        className={portfolioHome ? "flex-1 py-8 sm:py-12" : "flex-1 py-16"}
      >
        <Container>{children}</Container>
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
