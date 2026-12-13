// Original SFX (from the earlier client) played through Web Audio; muted state persists.
type Sfx = "chime" | "click" | "draw" | "error" | "place" | "victory";

let ctx: AudioContext | null = null;
const buffers = new Map<string, AudioBuffer>();
let muted = localStorage.getItem("inis.muted") === "1";
const listeners = new Set<(m: boolean) => void>();

function audio(): AudioContext | null {
  if (typeof AudioContext === "undefined") return null;
  ctx ??= new AudioContext();
  if (ctx.state === "suspended") ctx.resume().catch(() => {});
  return ctx;
}

async function load(name: string): Promise<AudioBuffer | null> {
  const a = audio();
  if (!a) return null;
  if (buffers.has(name)) return buffers.get(name)!;
  try {
    const r = await fetch(`${import.meta.env.BASE_URL}audio/${name}.wav`);
    const buf = await a.decodeAudioData(await r.arrayBuffer());
    buffers.set(name, buf);
    return buf;
  } catch { return null; }
}

export async function play(name: Sfx, volume = 0.6) {
  if (muted) return;
  const a = audio(), buf = await load(name);
  if (!a || !buf) return;
  const src = a.createBufferSource(), gain = a.createGain();
  gain.gain.value = volume;
  src.buffer = buf;
  src.connect(gain).connect(a.destination);
  src.start();
}

export function isMuted() { return muted; }
export function setMuted(m: boolean) {
  muted = m;
  localStorage.setItem("inis.muted", m ? "1" : "0");
  listeners.forEach((f) => f(m));
}
export function onMuted(f: (m: boolean) => void) { listeners.add(f); return () => { listeners.delete(f); }; }

/** Warm the cache after the first tap (browsers need a gesture before audio). */
export function prime() { (["chime", "click", "draw", "place", "victory", "error"] as Sfx[]).forEach((n) => load(n)); }
