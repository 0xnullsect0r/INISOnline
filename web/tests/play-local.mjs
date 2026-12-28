// Plays a full single-player game through the UI (the human seat clicks like a person would),
// at a phone and a desktop size. Fails if the table ever offers nothing to do, or on page errors.
//   node tests/play-local.mjs [baseUrl] [width] [height]
import { chromium } from "playwright";
const [base = "http://127.0.0.1:5317/", w = "844", h = "390"] = process.argv.slice(2);
const b = await chromium.launch();
const p = await b.newPage({ viewport: { width: +w, height: +h }, hasTouch: true });
const errors = [];
p.on("pageerror", (e) => errors.push(e.message));
await p.goto(base);
await p.getByRole("button", { name: "Play", exact: true }).click();
await p.getByRole("button", { name: "Start the game" }).click();
await p.locator(".table").waitFor();
await p.evaluate(() => { window.__fast = true; });

let actions = 0, idle = 0;
const t0 = Date.now();
while (Date.now() - t0 < 600_000) {
  if (await p.locator(".over").count()) break;
  let acted = false;
  const draft = p.locator(".draft-cards .card");
  if (await draft.count()) { await draft.first().click(); acted = true; }
  else if (await p.locator(".hand .card:not(:disabled)").count() && !(await p.locator(".picked").count())) {
    // Season turn: sometimes pass instead of playing, like a person would.
    const pass = p.locator(".moves .btn", { hasText: /^Pass$/ });
    if (actions % 5 === 4 && await pass.count()) await pass.click();
    else {
      // Tap where a person could: a point of the card that is on top (cards overlap in the fan).
      const at = await p.locator(".hand .card:not(:disabled)").first().evaluate((el) => {
        const r = el.getBoundingClientRect();
        for (let y = r.top + 12; y < Math.min(r.bottom, innerHeight) - 2; y += 8)
          for (let x = Math.max(r.left, 0) + 4; x < Math.min(r.right, innerWidth) - 2; x += 6)
            if (el.contains(document.elementFromPoint(x, y))) return { x, y };
        return null;
      });
      if (!at) throw new Error("a playable hand card has no tappable point on screen");
      await p.mouse.click(at.x, at.y);
    }
    acted = true;
  } else if (await p.locator(".picked").count()) {
    const tiles = p.locator(".tile.pickable");
    if (actions % 2 && await tiles.count()) await tiles.nth(actions % (await tiles.count())).click({ force: true });
    else await p.getByRole("button", { name: "Play now" }).click();
    acted = true;
  } else if (await p.locator(".moves .offer .card").count()) {
    await p.locator(".moves .offer .card").first().click(); acted = true;
  } else if (await p.locator(".moves .btn").count()) {
    await p.locator(".moves .btn").first().click(); acted = true;
  }
  if (acted) { actions++; idle = 0; await p.waitForTimeout(60); }
  else { idle++; await p.waitForTimeout(250); if (idle > 120) throw new Error("table stuck: nothing to do for 30 s"); }
}
const over = await p.locator(".over h1").textContent().catch(() => null);
await p.waitForTimeout(800);
await p.screenshot({ path: `/tmp/e2e-${w}x${h}.png` });
await b.close();
console.log(JSON.stringify({ size: `${w}x${h}`, actions, seconds: Math.round((Date.now() - t0) / 1000), result: over, errors: errors.slice(0, 5) }));
if (!over || errors.length) process.exit(1);
