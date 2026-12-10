import { messages, type Locale } from "../../localization/messages";

export function AdminUnavailable({ locale }: { locale: Locale }) {
  const copy = messages[locale];

  return (
    <main className="mx-auto w-full max-w-xl space-y-4 px-6 py-16">
      <h1 className="text-3xl font-bold">{copy.adminWorkspaceHeading}</h1>
      <p role="status">{copy.adminSessionUnavailable}</p>
      <a className="ui-action" data-variant="outline" href={`/${locale}/admin`}>
        {copy.adminRetry}
      </a>
    </main>
  );
}
