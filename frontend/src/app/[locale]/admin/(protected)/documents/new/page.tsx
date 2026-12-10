import { notFound } from "next/navigation";
import { AdminDocumentForm } from "../../../../../../features/admin/admin-document-form";
import { isLocale } from "../../../../../../localization/messages";

type NewDocumentPageProps = {
  params: Promise<{ locale: string }>;
  searchParams: Promise<{ [key: string]: string | string[] | undefined }>;
};

export default async function NewDocumentPage({ params, searchParams }: NewDocumentPageProps) {
  const [{ locale }, query] = await Promise.all([params, searchParams]);
  if (!isLocale(locale)) notFound();

  const documentId = query.documentId;
  if (Array.isArray(documentId) || (documentId && !isUuid(documentId))) notFound();

  return <AdminDocumentForm documentId={documentId} />;
}

function isUuid(value: string): boolean {
  return /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value);
}
