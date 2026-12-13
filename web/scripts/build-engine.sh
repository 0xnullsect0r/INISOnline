#!/usr/bin/env bash
# Publishes the C# rules engine (Inis.Wasm) to WebAssembly into public/engine/.
set -euo pipefail
cd "$(dirname "$0")/.."
OUT=$(mktemp -d)
dotnet publish ../Inis.Wasm/Inis.Wasm.csproj -c Release -o "$OUT" -v quiet -nologo
rm -rf public/engine && mkdir -p public/engine
cp -r "$OUT/wwwroot/_framework" public/engine/
find public/engine -name "*.gz" -delete -o -name "*.br" -delete
rm -rf "$OUT"
echo "engine: $(du -sh public/engine | cut -f1)"
