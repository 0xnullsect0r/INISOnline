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
