// Two people play a full online game through the UI against a real server, then delete their
// accounts in the app. node tests/play-online.mjs [appUrl] [serverApi]
import { chromium } from "playwright";
import { writeFileSync } from "node:fs";
const [app = "http://127.0.0.1:5317/", server = "https://inis.aricummings.com/api"] = process.argv.slice(2);
const b = await chromium.launch();
const tag = Math.random().toString(36).slice(2, 7);
const users = ["a", "b"].map((x) => ({ name: `webtest_${x}_${tag}`, pw: `pw-${tag}-${x}-${Date.now()}` }));
writeFileSync("/tmp/play-online-accounts.json", JSON.stringify(users));
const errors = [];

async function open(u, w, h) {
  const ctx = await b.newContext({ viewport: { width: w, height: h }, hasTouch: true });
  await ctx.addInitScript((s) => localStorage.setItem("inis.server", s), server);
  const p = await ctx.newPage();
  p.on("pageerror", (e) => errors.push(`${u.name}: ${e.message}`));
  await p.goto(app);
  await p.getByRole("button", { name: "Play online" }).click();
  await p.getByRole("button", { name: "New account" }).click();
  await p.getByLabel("Name").fill(u.name);
  await p.getByLabel("Password").fill(u.pw);
  await p.getByRole("button", { name: "Create account" }).click();
  await p.getByText("Signed in as").waitFor();
  return p;
}

const A = await open(users[0], 844, 390), B = await open(users[1], 1280, 800);
await A.getByRole("button", { name: "4", exact: true }).click();
await A.getByRole("button", { name: "Create a game" }).click();
const code = (await A.locator(".code-big").textContent()).trim();
await B.getByPlaceholder("Invite code").fill(code);
await B.getByRole("button", { name: "Join" }).click();
await B.locator(".lobby-seats").waitFor();
for (let i = 0; i < 4 && await A.getByRole("button", { name: "Computer", exact: true }).count(); i++) { await A.getByRole("button", { name: "Computer", exact: true }).first().click(); await A.waitForTimeout(500); }
await B.getByRole("button", { name: "I'm ready" }).click();
await A.getByRole("button", { name: "I'm ready" }).click();
await A.getByRole("button", { name: "Start the game" }).click();
await Promise.all([A.locator(".table").waitFor({ timeout: 20000 }), B.locator(".table").waitFor({ timeout: 20000 })]);

async function step(p, n) {
  if (await p.locator(".draft-cards .card").count()) { await p.locator(".draft-cards .card").first().click(); return true; }
  if (await p.locator(".picked").count()) { await p.getByRole("button", { name: "Play now" }).click(); return true; }
  if (await p.locator(".hand .card:not(:disabled)").count()) {
    const pass = p.locator(".moves .btn", { hasText: /^Pass$/ });
    if (n % 5 === 4 && await pass.count()) await pass.click(); else await p.locator(".hand .card:not(:disabled)").first().click();
    return true;
  }
  if (await p.locator(".moves .offer .card").count()) { await p.locator(".moves .offer .card").first().click(); return true; }
  if (await p.locator(".moves .btn").count()) { await p.locator(".moves .btn").first().click(); return true; }
  return false;
}
let n = 0, idle = 0; const t0 = Date.now();
while (Date.now() - t0 < 900_000) {
  if (await A.locator(".over").count() && await B.locator(".over").count()) break;
  const acted = (await step(A, n).catch(() => false)) | (await step(B, n).catch(() => false));
  if (acted) { n++; idle = 0; await A.waitForTimeout(120); } else { idle++; await A.waitForTimeout(300); if (idle > 150) throw new Error("stuck 45 s"); }
}
const result = await A.locator(".over h1").textContent();
await A.screenshot({ path: "/tmp/online-A.png" }); await B.screenshot({ path: "/tmp/online-B.png" });

for (const [p, u] of [[A, users[0]], [B, users[1]]]) {
  await p.getByRole("button", { name: "Back to the title" }).click().catch(() => {});
  if (!(await p.getByText("Signed in as").count())) { await p.getByRole("button", { name: "Play online" }).click().catch(() => {}); }
  await p.getByRole("button", { name: "Delete my account" }).click();
  await p.getByPlaceholder("Your password").fill(u.pw);
  await p.getByRole("button", { name: "Delete for good" }).click();
  await p.getByRole("button", { name: "Create account" }).or(p.getByRole("button", { name: "Sign in" }).last()).first().waitFor();
}
await b.close();
console.log(JSON.stringify({ actions: n, seconds: Math.round((Date.now() - t0) / 1000), result, errors: errors.slice(0, 5) }));
if (errors.length) process.exit(1);
