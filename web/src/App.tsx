import { useEffect, useState } from "react";
import { ArtPreview } from "./ui/ArtPreview";

function useHash() {
  const [hash, setHash] = useState(location.hash);
  useEffect(() => { const f = () => setHash(location.hash); addEventListener("hashchange", f); return () => removeEventListener("hashchange", f); }, []);
  return hash;
}

export default function App() {
  const hash = useHash();
  if (hash === "#/art") return <ArtPreview />;
  return <ArtPreview />;
}
