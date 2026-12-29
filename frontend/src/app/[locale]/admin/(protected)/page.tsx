import { notFound } from "next/navigation";
import Link from "next/link";
import { AdminDocumentList } from "../../../../features/admin/admin-document-list";
import { isLocale, messages } from "../../../../localization/messages";

export default async function AdminHomePage({
  params,
  searchParams,
}: {
  params: Promise<{ locale: string }>;
  searchParams: Promise<{ cursor?: string | string[] }>;
}) {
  const { locale } = await params;
  if (!isLocale(locale)) notFound();
  const query = await searchParams;
  const cursor = typeof query.cursor === "string" ? query.cursor : null;

  return (
    <section aria-labelledby="admin-content-heading" className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h2 id="admin-content-heading" className="text-2xl font-semibold">
          {messages[locale].adminContentHeading}
        </h2>
        <Link className="ui-action" data-variant="primary" href={`/${locale}/admin/documents/new`}>
          {messages[locale].adminUploadHeading}
        </Link>
      </div>
      <AdminDocumentList cursor={cursor} />
    </section>
  );
}
