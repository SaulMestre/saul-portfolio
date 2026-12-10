import { notFound } from "next/navigation";
import { AdminRevisionReview } from "../../../../../../../../features/admin/admin-revision-review";
import { isLocale } from "../../../../../../../../localization/messages";

export default async function RevisionPage({
  params,
}: {
  params: Promise<{ locale: string; documentId: string; revisionId: string }>;
}) {
  const { locale, documentId, revisionId } = await params;
  if (!isLocale(locale) || !isUuid(documentId) || !isUuid(revisionId)) notFound();

  return <AdminRevisionReview documentId={documentId} revisionId={revisionId} />;
}

function isUuid(value: string): boolean {
  return /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value);
}
