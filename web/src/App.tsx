import { useEffect, useMemo, useState } from "react";
import { ArtPreview } from "./ui/ArtPreview";
import { Title } from "./ui/Title";
import { NewGame } from "./ui/NewGame";
import { Table } from "./ui/Table";
import { loadCatalogue, type NewGameSpec } from "./engine/engine";
import { useLocalGame, savedGame } from "./game/useLocalGame";
import { useOnlineGame } from "./net/useOnlineGame";
import { Online } from "./ui/Online";
import { HowToPlay } from "./ui/HowToPlay";
import type { Catalogue, TerritoryDef } from "./game/types";

type Screen = { name: "title" } | { name: "new" } | { name: "local"; spec: NewGameSpec } | { name: "online" } | { name: "onlineGame"; gameId: string } | { name: "rules" };

export default function App() {
  const [cat, setCat] = useState<Catalogue | null>(null);
  const [screen, setScreen] = useState<Screen>({ name: "title" });
  useEffect(() => { loadCatalogue().then(setCat); }, []);
  const tdefs = useMemo(() => (cat ? Object.fromEntries(cat.territories.map((t) => [t.Id, t])) as Record<string, TerritoryDef> : {}), [cat]);
  const spec = screen.name === "local" ? screen.spec : null;
  const game = useLocalGame(spec);
  const online = useOnlineGame(screen.name === "onlineGame" ? screen.gameId : null);

  if (location.hash === "#/art") return <ArtPreview />;
  if (!cat) return <Loading />;
  switch (screen.name) {
    case "new": return <NewGame onBack={() => setScreen({ name: "title" })} onStart={(s) => setScreen({ name: "local", spec: s })} />;
    case "rules": return <HowToPlay onBack={() => setScreen({ name: "title" })} />;
    case "online": return <Online onBack={() => setScreen({ name: "title" })} onGame={(gameId) => setScreen({ name: "onlineGame", gameId })} />;
    case "onlineGame": return online ? <Table game={online} cat={cat} onExit={() => setScreen({ name: "online" })} /> : <Loading text="Joining the table…" />;
    case "local": return game ? <Table game={game} cat={cat} onExit={() => setScreen({ name: "title" })} /> : <Loading />;
    default: {
      const saved = savedGame();
      return <Title defs={tdefs} onContinue={saved ? () => setScreen({ name: "local", spec: saved }) : undefined} onPlay={() => setScreen({ name: "new" })} onOnline={() => setScreen({ name: "online" })} onRules={() => setScreen({ name: "rules" })} />;
    }
  }
}

function Loading({ text = "Gathering the clans…" }: { text?: string }) {
  return <div style={{ position: "fixed", inset: 0, display: "grid", placeItems: "center", color: "var(--text-3)" }}>{text}</div>;
}
