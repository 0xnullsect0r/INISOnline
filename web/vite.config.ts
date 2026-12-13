import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// VITE_BASE=/play/ for the copy served at inis.aricummings.com/play; "/" for the apps.
export default defineConfig({
  base: process.env.VITE_BASE ?? "/",
  plugins: [react()],
});
