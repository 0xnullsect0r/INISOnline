// A card face: parchment, a band coloured by type, name in the display face, a timing mark, rules text.
import type { CardDef } from "../game/types";
import "./card.css";

const TYPE_LABEL: Record<string, string> = { Action: "Action", EpicTale: "Epic Tale", Advantage: "Advantage" };

export function TimingMark({ timing }: { timing: CardDef["Timing"] }) {
  return (
    <span className="timing" title={timing === "Both" ? "Season or Triskel" : timing}>
      {(timing === "Season" || timing === "Both") && (
        <svg viewBox="-10 -10 20 20" aria-label="Season"><circle r="6.5" className="sun" /><circle r="2.5" className="sun-core" /></svg>
      )}
      {(timing === "Triskel" || timing === "Both") && (
        <svg viewBox="-10 -10 20 20" aria-label="Triskel">
          {[0, 120, 240].map((a) => (
            <path key={a} transform={`rotate(${a})`} d="M0,0 C0,-4 3,-7 6,-6 C8,-5 8,-2 6,-1.5" className="triskel" />
          ))}
        </svg>
      )}
    </span>
  );
}

export interface CardProps {
  def: CardDef;
  size?: "hand" | "full" | "mini";
  selected?: boolean;
  disabled?: boolean;
  onClick?: () => void;
  style?: React.CSSProperties;
}

export function Card({ def, size = "hand", selected, disabled, onClick, style }: CardProps) {
  return (
    <button
      type="button"
      className={`card card-${size} type-${def.Type}${selected ? " selected" : ""}${disabled ? " disabled" : ""}`}
      onClick={onClick}
      disabled={!onClick}
      style={style}
      aria-pressed={selected}
    >
      <span className="band">
        <span className="kind">{TYPE_LABEL[def.Type] ?? def.Type}</span>
        <TimingMark timing={def.Timing} />
      </span>
      <span className="name">{def.Name}</span>
      {size !== "mini" && <span className="text">{def.Text}</span>}
    </button>
  );
}

/** The back of a card (opponents' hands, decks). */
export function CardBack({ size = "mini" }: { size?: "mini" | "hand" }) {
  return <span className={`card card-${size} back`} aria-hidden />;
}
