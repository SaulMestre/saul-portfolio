import { Card } from "../../components/ui/card";
import { messages, type Locale } from "../../localization/messages";

export function QuestionEntry({ locale }: { locale: Locale }) {
  const copy = messages[locale];

  return (
    <Card>
      <label className="block font-medium" htmlFor="portfolio-question">
        {copy.questionLabel}
      </label>
      <textarea
        id="portfolio-question"
        className="mt-3 block min-h-24 w-full resize-none rounded-md border border-divider bg-surface-muted p-3 text-ink"
        rows={3}
        disabled
        aria-describedby="portfolio-question-availability"
      />
      <p id="portfolio-question-availability" className="mt-3 text-sm text-ink-muted">
        {copy.questionUnavailable}
      </p>
    </Card>
  );
}
