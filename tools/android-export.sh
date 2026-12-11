#!/usr/bin/env bash
# Export the Android client as a signed APK (sideload / GitHub Release) and AAB (Google Play).
#
#   tools/android-export.sh <version> <outdir>        e.g. tools/android-export.sh 1.1.0 dist
#
# Needs: godot (4.4 .NET) on PATH with export templates, ANDROID_HOME (SDK with
# build-tools + platform 35/36), a JDK 17+ (JAVA_HOME), and dotnet.
# Release signing comes from Godot's own env vars (nothing is written into the repo):
#   GODOT_ANDROID_KEYSTORE_RELEASE_PATH / _USER / _PASSWORD
# Without them it exports a debug-signed build (local testing only).
set -euo pipefail

VERSION=${1:?version, e.g. 1.1.0}
OUT=$(realpath -m "${2:?output dir}")
ROOT=$(cd "$(dirname "$0")/.." && pwd)
GAME=$ROOT/game
mkdir -p "$OUT"

# versionCode = X*1000000 + Y*10000 + Z*100 + 99 (pre-release suffixes count below the 99:
# not used, a pre-release tag gets the same code as the plain one and is not uploaded to Play).
IFS=. read -r X Y Z <<<"${VERSION%%-*}"
CODE=$(( X*1000000 + Y*10000 + Z*100 + 99 ))
echo "Android: version $VERSION (code $CODE)"

PRESETS=$GAME/export_presets.cfg
cp "$PRESETS" "$PRESETS.orig"
trap 'mv -f "$PRESETS.orig" "$PRESETS"' EXIT

set_opt() { # set_opt <key> <value> within the Android preset's options block
  python3 - "$PRESETS" "$1" "$2" <<'PY'
import re, sys
path, key, val = sys.argv[1:]
s = open(path).read()
m = re.search(r'(\[preset\.(\d+)\]\s*\n(?:(?!\[preset).*\n)*?name="Android"\n(?:.*\n)*?\[preset\.\2\.options\]\n)((?:(?!\[preset).*\n?)*)', s)
if not m:
    sys.exit("Android preset not found")
head, body = m.group(1), m.group(3)
line = f"{key}={val}\n"
if re.search(rf'^{re.escape(key)}=.*$', body, re.M):
    body = re.sub(rf'^{re.escape(key)}=.*\n?', line, body, count=1, flags=re.M)
else:
    body = line + body
s = s[:m.start()] + head + body + s[m.end():]
open(path, 'w').write(s)
PY
}

set_opt version/code "$CODE"
set_opt version/name "\"$VERSION\""
set_opt gradle_build/use_gradle_build true
set_opt gradle_build/min_sdk "\"24\""
set_opt gradle_build/target_sdk "\"36\""
set_opt architectures/arm64-v8a true
set_opt architectures/armeabi-v7a false
set_opt architectures/x86_64 true
set_opt screen/immersive_mode true
set_opt permissions/internet true
set_opt permissions/access_network_state true
set_opt permissions/access_wifi_state true
set_opt permissions/change_wifi_multicast_state true

# The Gradle template lives in game/android/build (git-ignored, installed per build).
if [ ! -f "$GAME/android/build/build.gradle" ]; then
  # Same as Editor > Project > Install Android Build Template: unpack android_source.zip.
  TPL=$(godot --version | sed -E 's/^([0-9.]+)\.([a-z]+)\.mono.*/\1.\2.mono/')
  SRC="${GODOT_TEMPLATES_DIR:-$HOME/.local/share/godot/export_templates}/$TPL/android_source.zip"
  [ -f "$SRC" ] || { echo "missing $SRC"; exit 1; }
  rm -rf "$GAME/android"; mkdir -p "$GAME/android/build"
  unzip -q "$SRC" -d "$GAME/android/build"
  echo "$TPL" > "$GAME/android/.build_version"
  touch "$GAME/android/build/.gdignore"
fi
# Godot 4.4's template compiles against SDK 34; Play wants a current target, so compile against 36.
sed -i -E 's/(compileSdk[[:space:]]*:[[:space:]]*)[0-9]+/\136/; s/(targetSdk[[:space:]]*:[[:space:]]*)[0-9]+/\136/' \
  "$GAME/android/build/config.gradle"
# Some Godot versions write the build-tools version too; use whatever 35+/36 is installed.
BT=$(ls "${ANDROID_HOME:-$HOME/Android/Sdk}/build-tools" | sort -V | tail -1)
sed -i -E "s/(buildTools[[:space:]]*:[[:space:]]*)'[^']+'/\1'$BT'/" "$GAME/android/build/config.gradle"

dotnet build "$GAME/INISOnline.sln" -c ExportRelease -v q

# Editor settings: SDK, JDK and a debug keystore (Godot reads these only from editor settings).
JAVA_SDK=${JAVA_HOME:?set JAVA_HOME (JDK 17+)}
SDK=${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Android/Sdk}}
CFG=${XDG_CONFIG_HOME:-$HOME/.config}/godot
DEBUG_KS=$CFG/inis-debug.keystore
mkdir -p "$CFG"
[ -f "$DEBUG_KS" ] || keytool -genkeypair -keystore "$DEBUG_KS" -storepass android -keypass android \
  -alias androiddebugkey -dname "CN=Android Debug,O=Android,C=US" -keyalg RSA -keysize 2048 -validity 10000 >/dev/null
ES=$CFG/editor_settings-4.4.tres
[ -f "$ES" ] || printf '[gd_resource type="EditorSettings" format=3]\n\n[resource]\n' > "$ES"
python3 - "$ES" "$SDK" "$JAVA_SDK" "$DEBUG_KS" <<'PY'
import re, sys
path, sdk, java, ks = sys.argv[1:]
s = open(path).read()
for k, v in {"export/android/android_sdk_path": sdk, "export/android/java_sdk_path": java,
             "export/android/debug_keystore": ks, "export/android/debug_keystore_user": "androiddebugkey",
             "export/android/debug_keystore_pass": "android"}.items():
    line = f'{k} = "{v}"'
    if re.search(rf'^{re.escape(k)} = .*$', s, re.M):
        s = re.sub(rf'^{re.escape(k)} = .*$', line, s, flags=re.M)
    else:
        s = s.rstrip("\n") + "\n" + line + "\n"
open(path, "w").write(s)
PY

MODE=--export-release
if [ -z "${GODOT_ANDROID_KEYSTORE_RELEASE_PATH:-}" ]; then
  echo "::warning::No release keystore: exporting debug-signed builds (not for Play)."
  MODE=--export-debug
fi

set_opt gradle_build/export_format 0
godot --headless --path "$GAME" $MODE "Android" "$OUT/INISOnline-$VERSION-android.apk"
set_opt gradle_build/export_format 1
godot --headless --path "$GAME" $MODE "Android" "$OUT/INISOnline-$VERSION-android.aab"

ls -la "$OUT"/INISOnline-"$VERSION"-android.*
