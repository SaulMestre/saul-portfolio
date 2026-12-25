import type { CharacterStage } from "./story-milestones";

// Original side-profile artwork, drawn in a 120 x 160 box with the ground at y = 151.
// It echoes the hero illustration and does not assert a likeness.
const skin = "#e9b18a";
const farSkin = "#cf9570";
const hair = "#b88b54";
const farHair = "#92693d";
const outline = "#674b39";

type Point = readonly [x: number, y: number];

function pivot([x, y]: Point) {
  return { transformOrigin: `${x}px ${y}px` };
}

function Leg({
  side,
  hip,
  segment,
  width,
  color,
  shoe,
}: {
  side: "near" | "far";
  hip: Point;
  segment: number;
  width: number;
  color: string;
  shoe: string;
}) {
  const [x, y] = hip;
  const knee: Point = [x, y + segment];
  const ankle = y + segment * 2 - 2;
  return (
    <g className="story-leg" data-side={side} style={pivot(hip)}>
      <line x1={x} y1={y} x2={x} y2={knee[1]} stroke={color} strokeWidth={width} />
      <g className="story-shin" data-side={side} style={pivot(knee)}>
        <line x1={x} y1={knee[1]} x2={x} y2={ankle - 3} stroke={color} strokeWidth={width - 1} />
        <path
          d={`M${x - 6} ${ankle + 5} v-5 q0 -5 6 -5 q4 0 6 3 q7 1 8 7 z`}
          fill={shoe}
          stroke="none"
        />
      </g>
    </g>
  );
}

function SwingingArm({
  side,
  shoulder,
  length,
  width,
  sleeve,
}: {
  side: "near" | "far";
  shoulder: Point;
  length: number;
  width: number;
  sleeve: string;
}) {
  const [x, y] = shoulder;
  const elbow: Point = [x - 2, y + length * 0.5];
  return (
    <g className="story-arm" data-side={side} style={pivot(shoulder)}>
      <line
        x1={elbow[0]}
        y1={elbow[1]}
        x2={x + 4}
        y2={y + length}
        stroke={side === "near" ? skin : farSkin}
        strokeWidth={width - 2}
      />
      <line x1={x} y1={y} x2={elbow[0]} y2={elbow[1]} stroke={sleeve} strokeWidth={width} />
    </g>
  );
}

function Head({ center, radius }: { center: Point; radius: number }) {
  const scale = radius / 16;
  return (
    <g transform={`translate(${center[0]} ${center[1]}) scale(${scale})`} stroke="none">
      <path
        d="M-14 2 C-15 -13 -6 -17 3 -16 C12 -15 15 -8 15 -2 L18.5 3.5 Q19 5.5 15.5 6 C15 13 9 16 2 16 C-8 16 -13 11 -14 2z"
        fill={skin}
      />
      <path
        d="M-13 9 C-19 0 -18 -16 -5 -19 C1 -23 14 -22 18 -13 C13 -9 7 -9 1 -10 C0 -5 -3 -3 -5 -2 C-6 4 -8 8 -13 9z"
        fill={hair}
      />
      <path d="M-12 -9 C-8 -16 0 -18 8 -17" stroke="#e6c18a" strokeWidth="2" fill="none" />
      <ellipse cx="-4" cy="3.5" rx="3" ry="4" fill="#dfa27a" />
      <path d="M7.5 -5 q3 -2 5.5 -0.5" stroke={farHair} strokeWidth="1.6" fill="none" />
      <ellipse cx="10" cy="0" rx="1.7" ry="2.3" fill="#303c34" />
      <path d="M7 9 q3.5 3 7 0" stroke="#8e5846" strokeWidth="1.8" fill="none" />
    </g>
  );
}

function BabyLimb({ side, pair, from, to }: BabyLimbProps) {
  const color = side === "near" ? "#7fd1ae" : "#57a988";
  const hand = side === "near" ? skin : farSkin;
  return (
    <g className="story-crawl-limb" data-side={side} data-pair={pair} style={pivot(from)}>
      <polyline points={`${from.join()} ${to.join()}`} stroke={color} strokeWidth="11" />
      <circle cx={to[0] + 2} cy={to[1] + 2} r="5" fill={hand} stroke="none" />
    </g>
  );
}
type BabyLimbProps = { side: "near" | "far"; pair: "arm" | "leg"; from: Point; to: Point };

function Baby() {
  return (
    <>
      <BabyLimb side="far" pair="arm" from={[70, 126]} to={[74, 143]} />
      <BabyLimb side="far" pair="leg" from={[37, 130]} to={[31, 143]} />
      <path
        d="M27 128 C25 113 36 106 48 109 C60 110 70 109 76 115 C80 125 72 134 60 134 C48 137 30 140 27 128z"
        fill="#7fd1ae"
        stroke="none"
      />
      <path
        d="M27 128 C25 113 36 106 47 109 C49 119 48 129 43 137 C34 138 28 135 27 128z"
        fill="#ffffff"
        stroke="none"
      />
      <BabyLimb side="near" pair="leg" from={[39, 129]} to={[35, 143]} />
      <BabyLimb side="near" pair="arm" from={[68, 125]} to={[72, 143]} />
      <g transform="translate(83 101) scale(1.12)" stroke="none">
        <path
          d="M-14 2 C-15 -13 -6 -17 3 -16 C12 -15 15 -8 15 -1 Q18.5 2 17.5 4 L15 5.5 C15 13 9 16 2 16 C-8 16 -13 11 -14 2z"
          fill={skin}
        />
        <path
          d="M-14 3 C-17 -10 -8 -19 4 -17 C-1 -14 -4 -11 -6 -5 C-8 0 -10 3 -14 3z"
          fill={hair}
        />
        <path d="M1 -17 q1 -7 7 -5" stroke={hair} strokeWidth="2.5" fill="none" />
        <ellipse cx="-4" cy="3.5" rx="3" ry="3.6" fill="#dfa27a" />
        <ellipse cx="9" cy="0" rx="2" ry="2.6" fill="#303c34" />
        <circle cx="6" cy="7" r="2.8" fill="#e58f7a" opacity="0.6" />
        <path d="M9 9 q2.5 2.5 5 0" stroke="#8e5846" strokeWidth="1.8" fill="none" />
      </g>
    </>
  );
}

function Child() {
  const hip: Point = [59, 118];
  return (
    <>
      <SwingingArm side="far" shoulder={[60, 96]} length={24} width={8} sleeve="#b7791f" />
      <Leg side="far" hip={hip} segment={15} width={10} color="#40547d" shoe="#a63d3d" />
      <Leg side="near" hip={hip} segment={15} width={10} color="#566c9b" shoe="#d95353" />
      <rect x="48" y="88" width="23" height="34" rx="9" fill="#f0b13c" stroke="none" />
      <path d="M48.5 101 h22 M48.5 108 h22" stroke="#fff3d6" strokeWidth="3" />
      <Head center={[61, 73]} radius={18} />
      <SwingingArm side="near" shoulder={[59, 96]} length={24} width={8} sleeve="#d99a2b" />
    </>
  );
}

function Student() {
  const hip: Point = [59, 109];
  return (
    <>
      <SwingingArm side="far" shoulder={[60, 81]} length={33} width={9} sleeve="#3c6fa8" />
      <Leg side="far" hip={hip} segment={19.5} width={11} color="#3d4a5c" shoe="#b9c4bd" />
      <Leg side="near" hip={hip} segment={19.5} width={11} color="#536378" shoe="#f1f5f2" />
      <rect x="32" y="76" width="21" height="33" rx="8" fill="#c65a3a" stroke="none" />
      <rect x="34" y="92" width="13" height="12" rx="3" fill="#a84629" stroke="none" />
      <rect x="47" y="73" width="24" height="40" rx="9" fill="#5b93d1" stroke="none" />
      <path d="M53 74 q9 10 -2 26" stroke="#a84629" strokeWidth="4" fill="none" />
      <Head center={[61, 56]} radius={17} />
      <SwingingArm side="near" shoulder={[60, 81]} length={33} width={9} sleeve="#4a82c0" />
    </>
  );
}

function Developer() {
  const hip: Point = [58, 101];
  return (
    <>
      <SwingingArm side="far" shoulder={[60, 67]} length={38} width={10} sleeve="#0b6b4c" />
      <Leg side="far" hip={hip} segment={23.5} width={12} color="#3d4a5c" shoe="#b9c4bd" />
      <Leg side="near" hip={hip} segment={23.5} width={12} color="#536378" shoe="#f1f5f2" />
      <path
        d="M45 68 Q46 57 58 57 Q71 57 72 69 L73 100 Q73 107 66 107 L50 107 Q44 107 44 100z"
        fill="#12986c"
        stroke="none"
      />
      <Head center={[61, 40]} radius={16.5} />
      <path d="M46 63 Q56 71 70 62 Q72 56 66 56 Q56 60 48 54 Q43 57 46 63z" fill="#0d7d58" />
      <g transform="rotate(-8 68 91)" stroke="none">
        <rect x="52" y="79" width="35" height="23" rx="3" fill="#526a61" />
        <rect x="53.5" y="80.5" width="32" height="20" rx="2" fill="#3a4d45" />
        <path
          d="M64 86 l-5 4.5 l5 4.5 M75 86 l5 4.5 l-5 4.5 M71 84.5 l-3 12"
          stroke="#a6f1c1"
          strokeWidth="2"
          fill="none"
        />
      </g>
      <polyline points="56,69 50,88 66,100" stroke="#0f8a62" strokeWidth="10" />
      <circle cx="69" cy="101" r="5.5" fill={skin} stroke="none" />
    </>
  );
}

const stageArtwork = { baby: Baby, child: Child, student: Student, developer: Developer };

export function StoryCharacter({ stage }: { stage: CharacterStage }) {
  const Artwork = stageArtwork[stage];
  return (
    <svg
      viewBox="0 0 120 160"
      className="story-figure"
      data-stage={stage}
      fill="none"
      stroke={outline}
      strokeWidth="0"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      <ellipse className="story-shadow" cx="60" cy="152" rx="30" ry="4" />
      <g className="story-bob">
        <Artwork />
      </g>
    </svg>
  );
}
