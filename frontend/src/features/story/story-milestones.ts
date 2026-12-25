import type { Locale } from "../../localization/messages";

export const characterStages = ["baby", "child", "student", "developer"] as const;
export type CharacterStage = (typeof characterStages)[number];

export const milestoneProps = [
  "blocks",
  "kite",
  "computer",
  "books",
  "office",
  "rocket",
  "flag",
] as const;
export type MilestoneProp = (typeof milestoneProps)[number];

type MilestoneText = {
  /** Year or period. Consecutive milestones with the same period are grouped. */
  period: string;
  title: string;
  description: string;
};

export type StoryMilestone = {
  id: string;
  stage: CharacterStage;
  prop: MilestoneProp;
  text: Record<Locale, MilestoneText>;
};

/**
 * Synthetic content. Replace the milestones with the owner-approved biography and
 * set this to false to remove the visible "example content" label.
 */
export const isExampleStory = true;

export const storyMilestones: readonly StoryMilestone[] = [
  {
    id: "beginning",
    stage: "baby",
    prop: "blocks",
    text: {
      es: {
        period: "Inicio",
        title: "Todo empieza a gatas",
        description: "Aquí contaré dónde y cuándo empieza mi historia.",
      },
      en: {
        period: "Start",
        title: "It all starts on all fours",
        description: "This is where I will tell where and when my story begins.",
      },
    },
  },
  {
    id: "curiosity",
    stage: "child",
    prop: "kite",
    text: {
      es: {
        period: "Infancia",
        title: "La edad de los porqués",
        description: "Aquí contaré qué despertó mi curiosidad.",
      },
      en: {
        period: "Childhood",
        title: "The age of asking why",
        description: "This is where I will tell what sparked my curiosity.",
      },
    },
  },
  {
    id: "first-computer",
    stage: "child",
    prop: "computer",
    text: {
      es: {
        period: "Infancia",
        title: "El primer ordenador",
        description: "Aquí contaré mi primer contacto con la informática.",
      },
      en: {
        period: "Childhood",
        title: "The first computer",
        description: "This is where I will tell how I first came across computing.",
      },
    },
  },
  {
    id: "studies",
    stage: "student",
    prop: "books",
    text: {
      es: {
        period: "Estudios",
        title: "Aprender el oficio",
        description: "Aquí contaré qué estudié y qué me llevé de esa etapa.",
      },
      en: {
        period: "Studies",
        title: "Learning the craft",
        description: "This is where I will tell what I studied and what I took from it.",
      },
    },
  },
  {
    id: "first-job",
    stage: "developer",
    prop: "office",
    text: {
      es: {
        period: "Trabajo",
        title: "El primer empleo",
        description: "Aquí contaré cómo empecé a trabajar en software.",
      },
      en: {
        period: "Work",
        title: "The first job",
        description: "This is where I will tell how I started working in software.",
      },
    },
  },
  {
    id: "key-project",
    stage: "developer",
    prop: "rocket",
    text: {
      es: {
        period: "Trabajo",
        title: "Un proyecto que marcó la diferencia",
        description: "Aquí contaré un proyecto del que esté orgulloso.",
      },
      en: {
        period: "Work",
        title: "A project that made a difference",
        description: "This is where I will tell about a project I am proud of.",
      },
    },
  },
  {
    id: "today",
    stage: "developer",
    prop: "flag",
    text: {
      es: {
        period: "Hoy",
        title: "Y lo que viene",
        description: "Aquí contaré en qué trabajo ahora y hacia dónde voy.",
      },
      en: {
        period: "Today",
        title: "And what comes next",
        description: "This is where I will tell what I work on now and where I am heading.",
      },
    },
  },
];

export type LocalizedMilestone = MilestoneText & {
  id: string;
  index: number;
  stage: CharacterStage;
  prop: MilestoneProp;
};

export type MilestoneGroup = { period: string; milestones: LocalizedMilestone[] };

export function localizeMilestones(
  milestones: readonly StoryMilestone[],
  locale: Locale,
): LocalizedMilestone[] {
  return milestones.map(({ id, stage, prop, text }, index) => ({
    id,
    index,
    stage,
    prop,
    ...text[locale],
  }));
}

export function groupByPeriod(milestones: readonly LocalizedMilestone[]): MilestoneGroup[] {
  const groups: MilestoneGroup[] = [];
  for (const milestone of milestones) {
    const current = groups.at(-1);
    if (current?.period === milestone.period) current.milestones.push(milestone);
    else groups.push({ period: milestone.period, milestones: [milestone] });
  }
  return groups;
}
