// The island: illustrated hex territories on a night sea, with buildings, clans and name ribbons.
// Flat-top axial hexes (the engine's HexQ/HexR); adjacency in the rules = touching hexes.
import { useMemo } from "react";
import type { ClanColor, GameState, TerritoryDef, TerritoryState } from "../game/types";
import { FALLBACK_ART, TERRITORY_ART } from "../art/territories";
import { usePanZoom } from "./usePanZoom";
import "./board.css";

const R = 100;                         // hex radius in SVG units
const SQ3 = Math.sqrt(3);
const HEX = Array.from({ length: 6 }, (_, i) => {
  const a = (Math.PI / 3) * i;
  return `${(R * Math.cos(a)).toFixed(2)},${(R * Math.sin(a)).toFixed(2)}`;
}).join(" ");

function centre(t: TerritoryState, i: number, n: number): [number, number] {
  if (t.HasHex) return [1.5 * R * t.HexQ, SQ3 * R * (t.HexR + t.HexQ / 2)];
  const a = (2 * Math.PI * i) / Math.max(n, 1);          // legacy saves: a ring
  return [Math.cos(a) * R * 2.2, Math.sin(a) * R * 2.2];
}

export interface BoardProps {
  state: GameState;
  defs: Record<string, TerritoryDef>;
  /** Territories that can be tapped now (highlighted); empty = none. */
  selectable?: Set<string>;
  selected?: string | null;
  /** Territory with an ongoing clash. */
  clashAt?: string | null;
  onPick?: (instanceId: string) => void;
  /** Allow pinch/wheel zoom and drag-pan (the game table). */
  zoomable?: boolean;
}

export function Board({ state, defs, selectable, selected, clashAt, onPick, zoomable }: BoardProps) {
  const pz = usePanZoom();
  const tiles = useMemo(() => {
    const ids = Object.keys(state.Territories).sort();
    return ids.map((id, i) => ({ t: state.Territories[id], c: centre(state.Territories[id], i, ids.length) }));
  }, [state.Territories]);

  const view = useMemo(() => {
    const xs = tiles.map((x) => x.c[0]), ys = tiles.map((x) => x.c[1]);
    const pad = R * 1.25;
    const minX = Math.min(...xs) - pad, maxX = Math.max(...xs) + pad;
    const minY = Math.min(...ys) - pad, maxY = Math.max(...ys) + pad;
    return { minX, minY, w: maxX - minX, h: maxY - minY };
  }, [tiles]);
  const { k, x, y } = zoomable ? pz.t : { k: 1, x: 0, y: 0 };
  const cx = view.minX + view.w / 2, cy = view.minY + view.h / 2;
  const transform = `translate(${cx + x * view.w} ${cy + y * view.h}) scale(${k}) translate(${-cx} ${-cy})`;

  const anySelectable = !!selectable && selectable.size > 0;

  return (
    <svg className="board" viewBox={`${view.minX} ${view.minY} ${view.w} ${view.h}`} preserveAspectRatio="xMidYMid meet"
      role="img" aria-label="The island" {...(zoomable ? pz.handlers : {})}>
      <defs>
        <clipPath id="hex"><polygon points={HEX} /></clipPath>
        <pattern id="waves" width="120" height="60" patternUnits="userSpaceOnUse" className="sea-waves">
          <path d="M8,18 q8,-6 16,0 t16,0" />
          <path d="M70,48 q8,-6 16,0 t16,0" />
        </pattern>
        <radialGradient id="seaLight" cx="50%" cy="45%" r="65%">
          <stop offset="0" stopColor="#173041" />
          <stop offset="1" stopColor="#0b131c" />
        </radialGradient>
        <radialGradient id="glow">
          <stop offset="0" stopColor="#f0c879" stopOpacity=".55" />
          <stop offset="1" stopColor="#f0c879" stopOpacity="0" />
        </radialGradient>
      </defs>

      <rect x="-5000" y="-5000" width="10000" height="10000" fill="url(#seaLight)" />
      <rect x="-5000" y="-5000" width="10000" height="10000" fill="url(#waves)" />

      <g transform={transform}>
      {/* shallows: a soft halo of lighter water hugging the coast */}
      <g className="shallows">
        {tiles.map(({ t, c }) => (
          <polygon key={t.InstanceId} points={HEX} transform={`translate(${c[0]} ${c[1]}) scale(1.16)`} />
        ))}
      </g>

      {tiles.map(({ t, c }) => {
        const def = defs[t.DefinitionId];
        const art = TERRITORY_ART[t.DefinitionId] ?? FALLBACK_ART;
        const canPick = anySelectable && selectable!.has(t.InstanceId);
        const dim = anySelectable && !canPick;
        const seed = [...t.DefinitionId].reduce((a, ch) => a * 31 + ch.charCodeAt(0), 7);
        return (
          <g
            key={t.InstanceId}
            className={`tile${canPick ? " pickable" : ""}${selected === t.InstanceId ? " selected" : ""}${dim ? " dim" : ""}${clashAt === t.InstanceId ? " clash" : ""}`}
            transform={`translate(${c[0]} ${c[1]})`}
            onClick={() => (canPick || !anySelectable) && onPick?.(t.InstanceId)}
          >
            <g clipPath="url(#hex)">
              <polygon points={HEX} fill={art.base} />
              {art.art(seed)}
              <polygon points={HEX} className="vignette" />
            </g>
            <polygon points={HEX} className="coast" stroke={art.edge} />
            <polygon points={HEX} className="ring" />
            {clashAt === t.InstanceId && <circle r={R * 0.9} fill="url(#glow)" className="clash-glow" />}
            <Buildings t={t} />
            <Clans t={t} players={state.Players.map((p) => p.Color)} />
            <g className="ribbon" transform={`translate(0 ${R * 0.6})`}>
              <rect x={-R * 0.62} y={-13} width={R * 1.24} height={26} rx={4} />
              <text y={5} style={{ fontSize: (def?.Name ?? "").length > 13 ? 12 : 15 }}>{def?.Name ?? t.DefinitionId}</text>
            </g>
          </g>
        );
      })}
      </g>
    </svg>
  );
}

function Buildings({ t }: { t: TerritoryState }) {
  const items: ("capital" | "sanctuary" | "citadel" | "festival")[] = [];
  if (t.HasCapital) items.push("capital");
  for (let i = 0; i < t.Citadels; i++) items.push("citadel");
  for (let i = 0; i < t.Sanctuaries; i++) items.push("sanctuary");
  if (t.HasFestival) items.push("festival");
  const w = 24;
  return (
    <g transform={`translate(${-((items.length - 1) * w) / 2} ${-R * 0.5})`}>
      {items.map((kind, i) => (
        <g key={i} transform={`translate(${i * w} 0)`} className={`bldg ${kind}`}>
          <circle r="12" />
          {kind === "capital" && <path d="M-7,4 L-7,-3 L-4,-1 L0,-7 L4,-1 L7,-3 L7,4 Z" />}
          {kind === "citadel" && <path d="M-6,6 L-6,-4 L-6,-7 L-3,-7 L-3,-4 L-1.5,-4 L-1.5,-7 L1.5,-7 L1.5,-4 L3,-4 L3,-7 L6,-7 L6,6 Z" />}
          {kind === "sanctuary" && <path d="M-6,6 L-6,-1 L0,-7 L6,-1 L6,6 Z M-2,6 L-2,1 L2,1 L2,6 Z" fillRule="evenodd" />}
          {kind === "festival" && <path d="M0,-7 L2,-2 L7,-2 L3,1 L4.5,6 L0,3 L-4.5,6 L-3,1 L-7,-2 L-2,-2 Z" />}
        </g>
      ))}
    </g>
  );
}

/** A standing clan figure (head + cloak), in the clan's colour, with a count when more than one. */
function Clans({ t, players }: { t: TerritoryState; players: ClanColor[] }) {
  const present = players.filter((c) => (t.Clans[c] ?? 0) > 0);
  const gap = 30;
  return (
    <g transform={`translate(${-((present.length - 1) * gap) / 2} ${R * 0.08})`}>
      {present.map((color, i) => {
        const n = t.Clans[color] ?? 0;
        return (
          <g key={color} transform={`translate(${i * gap} 0)`} className="clan" style={{ ["--clan" as string]: `var(--clan-${color})` }}>
            <ellipse cx="0" cy="13" rx="10" ry="3.5" className="shadow" />
            <path d="M-9,13 C-9,0 -6,-6 0,-6 C6,-6 9,0 9,13 Z" className="body" />
            <circle cx="0" cy="-11" r="6" className="body" />
            {n > 1 && (
              <g transform="translate(9 -16)">
                <circle r="8.5" className="count-bg" />
                <text y="3.6" className="count">{n}</text>
              </g>
            )}
          </g>
        );
      })}
    </g>
  );
}
