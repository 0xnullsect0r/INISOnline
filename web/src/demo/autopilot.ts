// Demo autopilot, only in builds made with VITE_DEMO=1 (the App Review screen recording): walks the
// app like a person would (taps shown as ripples, text typed letter by letter): register, create an
// online game with a computer seat, play a few moves, leave, delete the account.

const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

function ripple(x: number, y: number) {
  const d = document.createElement("div");
  d.style.cssText = `position:fixed;left:${x - 22}px;top:${y - 22}px;width:44px;height:44px;border-radius:50%;
    background:rgba(255,255,255,.55);border:2px solid #fff;pointer-events:none;z-index:99999;
    transition:transform .45s ease-out,opacity .45s ease-out;transform:scale(.6);opacity:1`;
  document.body.appendChild(d);
  requestAnimationFrame(() => { d.style.transform = "scale(1.4)"; d.style.opacity = "0"; });
  setTimeout(() => d.remove(), 600);
}

async function tap(el: Element | null, label: string) {
  console.log(`AUTOPILOT tap ${label}`);
  if (!el) throw new Error(`autopilot: nothing to tap for "${label}"`);
  (el as HTMLElement).scrollIntoView({ block: "center" });
  await sleep(250);
  const r = el.getBoundingClientRect();
  ripple(r.left + r.width / 2, r.top + r.height / 2);
  await sleep(220);
  (el as HTMLElement).click();
  await sleep(900);
}

/** The last visible, enabled button whose text matches. Waits for it. */
async function button(text: string | RegExp, timeout = 20000): Promise<HTMLButtonElement> {
  const t0 = Date.now();
  for (;;) {
    const found = Array.from(document.querySelectorAll("button")).filter((b) => {
      const s = (b.textContent ?? "").trim();
      const ok = typeof text === "string" ? s === text : text.test(s);
      return ok && !b.disabled && b.offsetParent !== null;
    });
    if (found.length) return found[found.length - 1];
    if (Date.now() - t0 > timeout) throw new Error(`autopilot: no button "${text}"`);
    await sleep(250);
  }
}

async function type(input: HTMLInputElement | null, text: string) {
  if (!input) throw new Error("autopilot: no input");
  await tap(input, "input");
  const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")!.set!;
  for (const ch of text) {
    setter.call(input, input.value + ch);
    input.dispatchEvent(new Event("input", { bubbles: true }));
    await sleep(70);
  }
  await sleep(400);
}

async function waitFor(pred: () => boolean, timeout = 60000) {
  const t0 = Date.now();
  while (!pred()) { if (Date.now() - t0 > timeout) throw new Error("autopilot: timed out"); await sleep(250); }
}

/** Take my turns for a while: draft picks, then card plays (tap card, then "Play now"). */
async function playMoves(moves: number) {
  let done = 0;
  const t0 = Date.now();
  while (done < moves && Date.now() - t0 < 150000) {
    const draft = document.querySelector(".draft-cards .card");
    if (draft) { await tap(draft, "draft card"); done++; continue; }
    const card = document.querySelector(".hand .card:not(:disabled)");
    if (card && !document.querySelector(".picked")) {
      await tap(card, "hand card");
      await sleep(1200);
      await tap(await button("Play now"), "Play now");
      done++;
      continue;
    }
    const offer = document.querySelector(".moves .offer .card");
    if (offer) { await tap(offer, "offered card"); done++; continue; }
    const other = document.querySelector(".moves .btn") as HTMLButtonElement | null;
    if (other) { await tap(other, "move"); done++; continue; }
    await sleep(400);
  }
}

export async function runAutopilot() {
  const name = `review_${Math.random().toString(36).slice(2, 7)}`;
  const password = `Inis-${Math.random().toString(36).slice(2, 10)}`;
  await button("Play online", 60000);                // the title screen, as launched
  await sleep(4000);
  await tap(await button("Play online"), "Play online");
  await tap(await button("New account"), "New account");
  await type(document.querySelector('input[autocomplete="username"]'), name);
  await type(document.querySelector('input[type="password"]'), password);
  await tap(await button("Create account"), "Create account");
  await button("Create a game");
  await sleep(1500);
  await tap(await button("2"), "2 players");
  await tap(await button("Create a game"), "Create a game");
  await sleep(1500);
  await tap(await button("Computer"), "Computer seat");
  await tap(await button("I'm ready"), "ready");
  await tap(await button("Start the game"), "Start");
  await waitFor(() => !!document.querySelector(".table"));
  await sleep(2500);
  await playMoves(14);
  await sleep(2500);
  await tap(document.querySelector('button[aria-label="Leave game"]'), "leave");
  await tap(await button("Delete my account"), "Delete my account");
  await type(document.querySelector('input[placeholder="Your password"]'), password);
  await sleep(800);
  await tap(await button("Delete for good"), "Delete for good");
  await button("Create account", 20000).catch(() => button("Sign in"));
  await sleep(4000);
  document.title = "AUTOPILOT DONE";
  console.log("AUTOPILOT DONE");
}
