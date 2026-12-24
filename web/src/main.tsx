import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import "@fontsource/alegreya-sc/700.css";
import "@fontsource/alegreya-sc/800.css";
import "@fontsource/alegreya-sans/400.css";
import "@fontsource/alegreya-sans/500.css";
import "@fontsource/alegreya-sans/700.css";
import "./ui/tokens.css";
import App from "./App";
import { Capacitor } from "@capacitor/core";
import { StatusBar, Style } from "@capacitor/status-bar";

if (Capacitor.isNativePlatform()) {
  StatusBar.setStyle({ style: Style.Dark }).catch(() => {});
  StatusBar.setBackgroundColor({ color: "#0b131c" }).catch(() => {});
}

import { prime } from "./audio/sound";
addEventListener("pointerdown", () => prime(), { once: true });

createRoot(document.getElementById("root")!).render(<StrictMode><App /></StrictMode>);

// App Review recording build only (VITE_DEMO=1): the app walks itself through the typical flow.
if (import.meta.env.VITE_DEMO === "1") {
  addEventListener("error", (e) => console.log("AUTOPILOT window error", e.message));
  addEventListener("unhandledrejection", (e) => console.log("AUTOPILOT unhandled", String(e.reason)));
  import("./demo/autopilot").then((m) => m.runAutopilot()).catch((e) => console.log("AUTOPILOT failed", String(e)));
}
