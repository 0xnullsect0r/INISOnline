import type { CapacitorConfig } from "@capacitor/cli";

// Same store identity as the Godot app it replaces: updates ship to the existing
// TestFlight / App Store / Google Play listings.
const config: CapacitorConfig = {
  appId: "com.aricummings.inisonline",
  appName: "INIS Online",
  webDir: "dist",
  backgroundColor: "#0b131c",
  android: { allowMixedContent: false },
  ios: { contentInset: "never", backgroundColor: "#0b131c" },
};

export default config;
