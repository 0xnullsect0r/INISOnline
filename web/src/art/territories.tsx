// Illustrated territory tiles: flat, inked shapes in a restrained per-terrain palette, drawn in a
// 200×200 box centred on (0,0) (flat-top hex of radius 100) and clipped to the hex by the caller.
// Original artwork for INIS Online.
import type { JSX } from "react";

/** Small deterministic PRNG so scattered details are stable between renders. */
function rand(seed: number) {
  let s = seed >>> 0 || 1;
  return () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296);
}

/** Points scattered inside the hex (radius ~82), deterministic per seed. */
function scatter(seed: number, n: number, rMax = 78) {
  const r = rand(seed);
  const pts: [number, number][] = [];
  let guard = 0;
  while (pts.length < n && guard++ < n * 20) {
    const x = (r() * 2 - 1) * rMax, y = (r() * 2 - 1) * rMax * 0.87;
    // inside a flat-top hex (approx) and not too close to another point
    if (Math.abs(y) > 86.6 * 0.9 || Math.abs(x) + Math.abs(y) * 0.577 > 92) continue;
    if (pts.some(([a, b]) => (a - x) ** 2 + (b - y) ** 2 < 260)) continue;
    pts.push([x, y]);
  }
  return pts;
}

const tuft = (x: number, y: number, c: string, k = 1) => (
  <path key={`t${x},${y}`} d={`M${x - 5 * k},${y} q${2 * k},${-9 * k} ${3 * k},${-11 * k} q${1 * k},${6 * k} ${2 * k},${7 * k} q${2 * k},${-6 * k} ${5 * k},${-8 * k} q${-1 * k},${7 * k} ${0},${12 * k} z`} fill={c} />
);

const pine = (x: number, y: number, s: number, c: string, c2: string) => (
  <g key={`p${x},${y}`} transform={`translate(${x} ${y}) scale(${s})`}>
    <ellipse cx="0" cy="2" rx="9" ry="3" fill="#0006" />
    <path d="M0,-26 L11,-4 L5,-4 L13,2 L-13,2 L-5,-4 L-11,-4 Z" fill={c} />
    <path d="M0,-26 L11,-4 L5,-4 L13,2 L0,2 Z" fill={c2} />
    <rect x="-1.5" y="2" width="3" height="5" fill="#3a2a1a" />
  </g>
);

const roundTree = (x: number, y: number, s: number, c: string, c2: string) => (
  <g key={`r${x},${y}`} transform={`translate(${x} ${y}) scale(${s})`}>
    <ellipse cx="0" cy="4" rx="10" ry="3.2" fill="#0006" />
    <rect x="-1.5" y="-2" width="3" height="7" fill="#3a2a1a" />
    <circle cx="0" cy="-9" r="10" fill={c} />
    <path d="M0,-19 a10,10 0 0 1 0,20 z" fill={c2} />
  </g>
);

const peak = (x: number, y: number, s: number, rock: string, shade: string, snow = true) => (
  <g key={`m${x},${y}`} transform={`translate(${x} ${y}) scale(${s})`}>
    <path d="M-34,0 L-4,-44 L30,0 Z" fill={rock} />
    <path d="M-4,-44 L30,0 L6,0 L2,-18 Z" fill={shade} />
    {snow && <path d="M-4,-44 L-14,-29 L-8,-31 L-3,-26 L3,-32 L8,-29 Z" fill="#f2f0ea" />}
  </g>
);

const stone = (x: number, y: number, h: number, c: string, c2: string) => (
  <g key={`s${x},${y}`}>
    <ellipse cx={x} cy={y + 1} rx="6" ry="2.2" fill="#0005" />
    <path d={`M${x - 4.5},${y} L${x - 3.5},${y - h} Q${x},${y - h - 3} ${x + 3.5},${y - h} L${x + 4.5},${y} Z`} fill={c} />
    <path d={`M${x},${y - h - 1.5} Q${x + 2.5},${y - h - 1} ${x + 3.5},${y - h} L${x + 4.5},${y} L${x},${y} Z`} fill={c2} />
  </g>
);

type Art = (seed: number) => JSX.Element;

/** Each territory: a base colour for the land and an illustration on top. */
export const TERRITORY_ART: Record<string, { base: string; edge: string; art: Art }> = {
  "territory.meadows": {
    base: "#8fb565", edge: "#5d7d3c",
    art: (seed) => (
      <g>
        <path d="M-100,20 C-40,0 30,40 100,10 L100,100 L-100,100 Z" fill="#7ea653" />
        {scatter(seed, 16).map(([x, y]) => tuft(x, y + 6, "#5f8a3a"))}
        {scatter(seed + 7, 22).map(([x, y], i) => <circle key={i} cx={x} cy={y} r="2.2" fill={i % 3 ? "#f3ecd2" : "#f0c84b"} />)}
      </g>
    ),
  },
  "territory.forest": {
    base: "#3f6b45", edge: "#24432a",
    art: (seed) => (
      <g>
        <path d="M-100,-10 C-50,-30 20,0 100,-20 L100,100 L-100,100 Z" fill="#37603d" />
        {scatter(seed, 13, 74).sort((a, b) => a[1] - b[1]).map(([x, y], i) =>
          i % 4 === 0 ? roundTree(x, y + 10, 1.05, "#4f8a4a", "#3e7239") : pine(x, y + 12, 1.05, "#2b5a33", "#234a2a"))}
      </g>
    ),
  },
  "territory.mountains": {
    base: "#8a9196", edge: "#5a6168",
    art: () => (
      <g>
        <path d="M-100,30 C-40,15 40,45 100,25 L100,100 L-100,100 Z" fill="#7b8388" />
        {peak(-30, 22, 1.25, "#6e777d", "#545c62")}
        {peak(26, 34, 1.45, "#757e84", "#5a6268")}
        {peak(-2, 62, 0.8, "#6a7278", "#50585e", false)}
      </g>
    ),
  },
  "territory.highlands": {
    base: "#9a8f5b", edge: "#6c6238",
    art: (seed) => (
      <g>
        <path d="M-100,-20 C-60,-45 -20,-10 20,-30 S80,-35 100,-25 L100,100 L-100,100 Z" fill="#8a7f4c" />
        <path d="M-100,25 C-50,5 0,35 50,15 S90,20 100,25 L100,100 L-100,100 Z" fill="#7a703f" />
        {peak(34, -6, 0.7, "#7d7a6c", "#615e52", false)}
        {scatter(seed, 6, 70).map(([x, y]) => <ellipse key={x} cx={x} cy={y + 30} rx="6" ry="3.5" fill="#6d6a5c" />)}
        {scatter(seed + 3, 10).map(([x, y]) => tuft(x, y, "#6a6232", 0.8))}
      </g>
    ),
  },
  "territory.misty_lands": {
    base: "#7f938a", edge: "#55665f",
    art: (seed) => (
      <g>
        {scatter(seed, 8, 74).map(([x, y]) => tuft(x, y, "#5e7369"))}
        {[-40, -8, 26, 56].map((y, i) => (
          <path key={y} d={`M${-90 + i * 9},${y} C-40,${y - 10} 20,${y + 8} ${90 - i * 6},${y - 4}`} stroke="#e8eee9" strokeOpacity={0.55 - i * 0.06} strokeWidth={10 - i} strokeLinecap="round" fill="none" />
        ))}
      </g>
    ),
  },
  "territory.cove": {
    base: "#d8c48f", edge: "#a99257",
    art: () => (
      <g>
        <path d="M100,-90 C40,-50 30,10 60,50 C80,75 95,80 100,90 Z" fill="#3f7c97" />
        <path d="M100,-90 C48,-48 40,8 66,46 C82,68 95,78 100,86" stroke="#f1ead2" strokeWidth="3" fill="none" />
        <path d="M78,-20 q6,-3 12,0 M70,14 q6,-3 12,0" stroke="#bfe0ea" strokeWidth="2" fill="none" />
        <g transform="translate(-18 6)">
          <path d="M-14,0 L14,0 L9,7 L-9,7 Z" fill="#6b4a2c" />
          <path d="M0,-24 L0,0 M0,-22 L14,-2 L0,-2 Z" stroke="#4a3320" strokeWidth="1.6" fill="#f1ead2" />
        </g>
        <path d="M-80,40 q8,-6 16,0 t16,0" stroke="#b49c62" strokeWidth="2.5" fill="none" />
      </g>
    ),
  },
  "territory.salt_mine": {
    base: "#b9b4a4", edge: "#8a8574",
    art: (seed) => (
      <g>
        <path d="M-60,40 L-30,-10 L10,-30 L50,0 L70,40 Z" fill="#a6a08e" />
        {scatter(seed, 9, 60).map(([x, y], i) => (
          <g key={i} transform={`translate(${x} ${y + 10}) rotate(${(i * 37) % 40 - 20})`}>
            <path d="M0,-14 L5,-4 L3,6 L-3,6 L-5,-4 Z" fill="#f4f3ee" />
            <path d="M0,-14 L5,-4 L3,6 L0,6 Z" fill="#d6d4cc" />
          </g>
        ))}
      </g>
    ),
  },
  "territory.iron_mine": {
    base: "#8e6a4c", edge: "#5d4230",
    art: (seed) => (
      <g>
        <path d="M-100,-10 C-40,-45 40,-25 100,-40 L100,100 L-100,100 Z" fill="#7d5c40" />
        <path d="M-30,20 L-30,-6 Q0,-34 30,-6 L30,20 Z" fill="#3a2a1e" />
        <path d="M-34,22 L-34,-8 Q0,-40 34,-8 L34,22" stroke="#5a3e28" strokeWidth="5" fill="none" />
        <path d="M-60,50 L60,50 M-50,44 L-50,56 M-20,44 L-20,56 M10,44 L10,56 M40,44 L40,56" stroke="#4a3626" strokeWidth="3" />
        {scatter(seed, 10, 70).map(([x, y], i) => <circle key={i} cx={x} cy={y} r="2.6" fill="#b56b4a" />)}
      </g>
    ),
  },
  "territory.stone_circle": {
    base: "#86a46a", edge: "#5a7444",
    art: () => {
      const stones = Array.from({ length: 9 }, (_, i) => {
        const a = (i / 9) * Math.PI * 2;
        return [Math.cos(a) * 44, Math.sin(a) * 26 + 8] as [number, number];
      }).sort((a, b) => a[1] - b[1]);
      return (
        <g>
          <ellipse cx="0" cy="8" rx="52" ry="32" fill="#77955c" />
          <ellipse cx="0" cy="8" rx="30" ry="17" fill="#8fae71" />
          {stones.map(([x, y]) => stone(x, y, 18, "#9ea3a3", "#7f8585"))}
          {stone(0, 10, 12, "#a8adad", "#868c8c")}
        </g>
      );
    },
  },
  "territory.swamp": {
    base: "#5f7050", edge: "#3e4c33",
    art: (seed) => (
      <g>
        {[[-30, -20, 30, 12], [24, 20, 34, 13], [-40, 40, 22, 9], [40, -36, 18, 7]].map(([x, y, rx, ry]) => (
          <g key={x}>
            <ellipse cx={x} cy={y} rx={rx} ry={ry} fill="#3d5a52" />
            <ellipse cx={x - rx * 0.2} cy={y - ry * 0.25} rx={rx * 0.5} ry={ry * 0.3} fill="#557a70" />
          </g>
        ))}
        {scatter(seed, 12, 76).map(([x, y], i) => (
          <g key={i} stroke="#2f3d25" strokeWidth="1.6" strokeLinecap="round">
            <path d={`M${x},${y} l-2,-12 M${x + 3},${y} l1,-14 M${x + 6},${y} l3,-10`} />
            <ellipse cx={x + 3} cy={y - 14} rx="1.4" ry="3" fill="#6b4a2c" stroke="none" />
          </g>
        ))}
      </g>
    ),
  },
  "territory.lost_vale": {
    base: "#6f9a63", edge: "#4a6c41",
    art: (seed) => (
      <g>
        <path d="M-100,-100 L-30,-100 C-10,-40 -50,0 -20,40 C0,70 -20,90 -10,100 L-100,100 Z" fill="#5f8955" />
        <path d="M100,-100 L40,-100 C30,-40 60,0 30,40 C10,70 30,90 20,100 L100,100 Z" fill="#5f8955" />
        <path d="M5,-100 C20,-40 -20,0 5,40 C25,70 0,90 5,100" stroke="#d6c28c" strokeWidth="7" fill="none" strokeLinecap="round" />
        {scatter(seed, 6, 70).filter(([x]) => Math.abs(x) > 35).map(([x, y]) => roundTree(x, y, 0.8, "#4f7f45", "#406a38"))}
      </g>
    ),
  },
  "territory.tir_na_nog": {
    base: "#4e6f78", edge: "#2f4a52",
    art: (seed) => (
      <g>
        <circle cx="0" cy="-4" r="42" fill="#d8a24a" opacity=".22" />
        <circle cx="0" cy="-4" r="26" fill="#f0c879" opacity=".25" />
        <path d="M-26,34 L-26,-10 Q0,-46 26,-10 L26,34 L16,34 L16,-8 Q0,-30 -16,-8 L-16,34 Z" fill="#9aa3a0" />
        <path d="M16,34 L16,-8 Q0,-30 -16,-8 L-16,34 Z" fill="#f0c879" opacity=".55" />
        <path d="M-30,34 L30,34" stroke="#6f7875" strokeWidth="4" />
        {scatter(seed, 12, 80).map(([x, y], i) => <circle key={i} cx={x} cy={y} r={i % 4 ? 1.2 : 2} fill="#f4e7c2" opacity=".8" />)}
      </g>
    ),
  },
  "territory.hills": {
    base: "#7fae5a", edge: "#55803a",
    art: (seed) => (
      <g>
        <path d="M-100,-10 C-70,-60 -20,-60 10,-10 Z" fill="#6f9f4d" />
        <path d="M-40,40 C-10,-20 50,-20 90,40 Z" fill="#679645" />
        <path d="M-100,80 C-60,30 0,30 40,80 Z" fill="#76a552" />
        {scatter(seed, 8).map(([x, y]) => tuft(x, y, "#4f7d34", 0.8))}
      </g>
    ),
  },
  "territory.valley": {
    base: "#83b063", edge: "#587f40",
    art: (seed) => (
      <g>
        <path d="M-100,-60 C-40,-30 -60,20 0,30 C60,40 50,70 100,80" stroke="#4d8fae" strokeWidth="13" fill="none" strokeLinecap="round" />
        <path d="M-100,-60 C-40,-30 -60,20 0,30 C60,40 50,70 100,80" stroke="#7fbfd8" strokeWidth="4" fill="none" strokeDasharray="6 10" strokeLinecap="round" />
        {scatter(seed, 7, 74).filter(([x, y]) => Math.abs(y - (x * 0.6)) > 22).map(([x, y]) => roundTree(x, y, 0.75, "#5b8f45", "#4a7a39"))}
      </g>
    ),
  },
  "territory.plains": {
    base: "#cdb05a", edge: "#97803a",
    art: () => (
      <g>
        {Array.from({ length: 13 }, (_, i) => -90 + i * 15).map((y, i) => (
          <path key={y} d={`M-100,${y} C-30,${y - 8} 30,${y + 8} 100,${y}`} stroke={i % 2 ? "#b8993f" : "#dcc06c"} strokeWidth="6" fill="none" />
        ))}
        <g transform="translate(30 -10)">
          <path d="M-10,8 L10,8 L10,-4 L0,-12 L-10,-4 Z" fill="#8a6a44" />
          <path d="M-12,-3 L0,-14 L12,-3" stroke="#5b4630" strokeWidth="3" fill="none" />
        </g>
      </g>
    ),
  },
  "territory.moor": {
    base: "#8a6f7c", edge: "#5d4653",
    art: (seed) => (
      <g>
        <path d="M-100,10 C-40,-10 20,25 100,0 L100,100 L-100,100 Z" fill="#7b6170" />
        {scatter(seed, 26).map(([x, y], i) => <circle key={i} cx={x} cy={y} r={2 + (i % 3)} fill={i % 2 ? "#a77b97" : "#6e5363"} />)}
        <g transform="translate(-24 -8)">
          <path d="M0,12 L0,-6 M0,-2 L-8,-12 M0,-6 L7,-16" stroke="#3a2a24" strokeWidth="3" strokeLinecap="round" />
        </g>
      </g>
    ),
  },
};

export const FALLBACK_ART = { base: "#7a8a6a", edge: "#4e5a43", art: (() => <g />) as Art };
