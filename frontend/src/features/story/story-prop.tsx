import type { ReactNode } from "react";
import type { MilestoneProp } from "./story-milestones";

// Original scenery, drawn in a 100 x 100 box standing on the bottom edge.
const artwork: Record<MilestoneProp, ReactNode> = {
  blocks: (
    <>
      <rect x="14" y="66" width="32" height="32" rx="4" fill="#e58f5a" />
      <rect x="50" y="66" width="32" height="32" rx="4" fill="#5b93d1" />
      <rect x="32" y="31" width="32" height="32" rx="4" fill="#12986c" />
      <path
        d="M24 90 l6 -16 l6 16 M27 85 h6 M60 74 v16 h6 a4 4 0 0 0 0 -8 h-6 h5 a4 4 0 0 0 0 -8z M54 41 a7 7 0 1 0 0 12"
        stroke="#ffffff"
        strokeWidth="3"
      />
    </>
  ),
  kite: (
    <>
      <path d="M62 46 C70 62 40 70 48 98" stroke="var(--ui-control-border)" strokeWidth="2" />
      <path d="M60 2 L80 22 L62 46 L42 22z" fill="#d95353" />
      <path d="M60 2 L62 46 L80 22z" fill="#f0b13c" />
      <path d="M64 58 l8 -3 l-2 8z M52 74 l-8 -4 l1 9z" fill="#5b93d1" />
    </>
  ),
  computer: (
    <>
      <path d="M8 76 h84 M18 76 v22 M82 76 v22" stroke="#92693d" strokeWidth="6" />
      <rect x="26" y="26" width="48" height="38" rx="5" fill="#cfd8d2" />
      <rect x="31" y="31" width="38" height="25" rx="2" fill="#15231d" />
      <path d="M36 38 l5 4 l-5 4 M45 47 h10" stroke="#34d399" strokeWidth="3" />
      <path d="M43 64 h14 l3 9 h-20z" fill="#a9b7af" />
    </>
  ),
  books: (
    <>
      <rect x="14" y="84" width="66" height="14" rx="3" fill="#5b93d1" />
      <rect x="22" y="70" width="58" height="14" rx="3" fill="#d95353" />
      <rect x="16" y="56" width="58" height="14" rx="3" fill="#12986c" />
      <path d="M24 91 h12 M32 77 h12 M26 63 h12" stroke="#ffffff" strokeWidth="3" />
      <path d="M46 26 L78 38 L46 50 L14 38z" fill="#40547d" />
      <path d="M28 44 v8 q18 9 36 0 v-8 l-18 7z" fill="#566c9b" />
      <path d="M46 38 L72 43 v12" stroke="#f0b13c" strokeWidth="2.5" />
    </>
  ),
  office: (
    <>
      <rect x="20" y="10" width="42" height="88" rx="4" fill="#7d95a8" />
      <rect x="58" y="40" width="32" height="58" rx="4" fill="#5f7689" />
      <path
        d="M29 22 h8 M45 22 h8 M29 36 h8 M45 36 h8 M29 50 h8 M45 50 h8 M29 64 h8 M45 64 h8 M68 52 h12 M68 66 h12 M68 80 h12"
        stroke="#ffe5a3"
        strokeWidth="7"
        strokeLinecap="butt"
      />
      <rect x="34" y="78" width="14" height="20" rx="2" fill="#33454f" />
    </>
  ),
  rocket: (
    <>
      <path d="M30 98 h40" stroke="var(--ui-control-border)" strokeWidth="5" />
      <path d="M43 80 q7 22 14 0z" fill="#f0b13c" />
      <path d="M36 54 L22 74 v10 l16 -8z M64 54 L78 74 v10 l-16 -8z" fill="#d95353" />
      <path d="M50 4 C70 22 70 54 62 80 H38 C30 54 30 22 50 4z" fill="#eef3f0" />
      <path d="M50 4 C58 11 63 20 65 29 H35 C37 20 42 11 50 4z" fill="#12986c" />
      <circle cx="50" cy="45" r="8" fill="#5b93d1" stroke="#40547d" strokeWidth="3" />
    </>
  ),
  flag: (
    <>
      <path d="M8 98 Q46 62 92 98z" fill="#4f8a6d" />
      <path d="M48 82 V10" stroke="#92693d" strokeWidth="5" />
      <path d="M50 12 C62 4 72 20 88 12 V42 C72 50 62 34 50 42z" fill="#12986c" />
      <path d="M64 21 l-5 6 l5 6 M74 22 l5 6 l-5 6" stroke="#ffffff" strokeWidth="2.5" />
    </>
  ),
};

export function StoryProp({ prop }: { prop: MilestoneProp }) {
  return (
    <svg
      viewBox="0 0 100 100"
      className="story-prop"
      fill="none"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      {artwork[prop]}
    </svg>
  );
}
