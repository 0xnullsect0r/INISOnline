// REST client for the INIS server (auth, lobbies), with stored sign-in and silent token refresh.
const DEFAULT_SERVER = "https://inis.aricummings.com/api";

export function serverUrl(): string {
  return (localStorage.getItem("inis.server") || import.meta.env.VITE_INIS_SERVER || DEFAULT_SERVER).replace(/\/$/, "");
}

export interface Session { accessToken: string; refreshToken: string; username: string }

export function session(): Session | null {
  try { return JSON.parse(localStorage.getItem("inis.session") || "null"); } catch { return null; }
}
function saveSession(s: Session | null) {
  if (s) localStorage.setItem("inis.session", JSON.stringify(s)); else localStorage.removeItem("inis.session");
}

export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) { super(message); this.status = status; }
}

const demo = import.meta.env.VITE_DEMO === "1";

async function raw(method: string, path: string, body?: unknown, token?: string): Promise<Response> {
  if (demo) console.log(`AUTOPILOT api ${method} ${path}`);
  const r = await fetch(serverUrl() + path, {
    method,
    headers: { "Content-Type": "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (demo) console.log(`AUTOPILOT api ${method} ${path} -> ${r.status}`);
  return r;
}

async function parse<T>(r: Response): Promise<T> {
  const text = await r.text();
  const data = text ? JSON.parse(text) : {};
  if (!r.ok) throw new ApiError(r.status, data.error || data.title || (r.status === 401 ? "Please sign in again." : `Server error (${r.status})`));
  return data as T;
}

let refreshing: Promise<Session | null> | null = null;
async function refresh(): Promise<Session | null> {
  const s = session();
  if (!s) return null;
  refreshing ??= (async () => {
    const r = await raw("POST", "/auth/refresh", { refreshToken: s.refreshToken });
    if (!r.ok) { saveSession(null); return null; }
    const t = await r.json();
    const next = { accessToken: t.accessToken, refreshToken: t.refreshToken, username: t.username ?? s.username };
    saveSession(next);
    return next;
  })().finally(() => { refreshing = null; });
  return refreshing;
}

/** An authenticated call; refreshes the access token once on 401. */
export async function api<T = unknown>(method: string, path: string, body?: unknown): Promise<T> {
  let s = session();
  if (!s) throw new ApiError(401, "Please sign in.");
  let r = await raw(method, path, body, s.accessToken);
  if (r.status === 401 && (s = await refresh())) r = await raw(method, path, body, s.accessToken);
  return parse<T>(r);
}

/** A fresh access token for the WebSocket (refreshing it if it is close to expiry). */
export async function wsToken(): Promise<string> {
  const s = session();
  if (!s) throw new ApiError(401, "Please sign in.");
  try {
    const exp = JSON.parse(atob(s.accessToken.split(".")[1].replace(/-/g, "+").replace(/_/g, "/"))).exp as number;
    if (exp * 1000 - Date.now() < 60_000) return (await refresh())?.accessToken ?? s.accessToken;
  } catch { /* not a JWT we can read: use it as is */ }
  return s.accessToken;
}

export function wsUrl(path: string, token: string) {
  return serverUrl().replace(/^http/, "ws") + path + `?access_token=${encodeURIComponent(token)}`;
}

export async function signIn(kind: "login" | "register", username: string, password: string): Promise<Session> {
  const t = await parse<{ accessToken: string; refreshToken: string; username: string }>(
    await raw("POST", `/auth/${kind}`, { username, password }));
  const s = { accessToken: t.accessToken, refreshToken: t.refreshToken, username: t.username ?? username };
  saveSession(s);
  return s;
}

export function signOut() { saveSession(null); }

export async function deleteAccount(password: string) {
  await api("POST", "/auth/account/delete", { password });
  saveSession(null);
}

// ---- lobbies ----
export interface LobbySeat { index: number; occupant?: string; isAi: boolean; ready: boolean; open: boolean; you: boolean }
export interface Lobby { id: string; inviteCode: string; isHost: boolean; started: boolean; gameId?: string; seats: LobbySeat[] }

export const lobbies = {
  create: (capacity: number) => api<Lobby>("POST", "/lobbies", { capacity }),
  joinByCode: (code: string) => api<Lobby>("POST", "/lobbies/join", { code: code.trim().toUpperCase() }),
  get: (id: string) => api<Lobby>("GET", `/lobbies/${id}`),
  ready: (id: string, ready: boolean) => api<Lobby>("POST", `/lobbies/${id}/ready`, { ready }),
  seatAi: (id: string, index: number, ai: boolean) => api<Lobby>("POST", `/lobbies/${id}/seats/${index}/ai`, { ai }),
  leave: (id: string) => api("POST", `/lobbies/${id}/leave`, {}),
  start: (id: string) => api<{ gameId?: string }>("POST", `/lobbies/${id}/start`, {}),
};
