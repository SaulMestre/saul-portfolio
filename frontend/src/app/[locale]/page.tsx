import { notFound } from "next/navigation";
import { SiteLayout } from "../../components/layout/site-layout";
import { isLocale } from "../../localization/messages";
import { PortfolioShell } from "../../features/shell/portfolio-shell";
import { loadPublicProjects } from "../../features/projects/public-projects";

export const dynamic = "force-dynamic";

export default async function HomePage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  if (!isLocale(locale)) notFound();

  const projects = await loadPublicProjects(locale, process.env.PORTFOLIO_API_URL);
  return (
    <SiteLayout locale={locale} portfolioHome>
      <PortfolioShell locale={locale} projects={projects} />
    </SiteLayout>
  );
}
