#!/usr/bin/env python3
"""Stamp a release version into the export presets and the MSI definition.

    tools/set-version.py 1.1.0        (a leading "v" and any "-rc.N" suffix are accepted)

Android's version is set by tools/android-export.sh (it also needs the versionCode).
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
raw = sys.argv[1].lstrip("v")
plain = raw.split("-", 1)[0]
if not re.fullmatch(r"\d+\.\d+\.\d+", plain):
    sys.exit(f"bad version: {sys.argv[1]}")

presets = ROOT / "game" / "export_presets.cfg"
s = presets.read_text()
for key in ("application/short_version", "application/version"):
    s = re.sub(rf'^{re.escape(key)}=".*"$', f'{key}="{plain}"', s, flags=re.M)
for key in ("application/file_version", "application/product_version"):
    s = re.sub(rf'^{re.escape(key)}=".*"$', f'{key}="{plain}.0"', s, flags=re.M)
presets.write_text(s)

wxs = ROOT / "packaging" / "windows" / "INISOnline.wxs"
w = wxs.read_text()
w = re.sub(r'Version="[0-9.]+"', f'Version="{plain}.0"', w, count=1)
wxs.write_text(w)

meta = ROOT / "packaging" / "linux" / "com.aricummings.INISOnline.metainfo.xml"
if meta.exists():
    m = meta.read_text()
    if "<releases>" not in m:
        m = m.replace("</component>", f'  <releases>\n    <release version="{plain}"/>\n  </releases>\n</component>')
    else:
        m = re.sub(r'<releases>.*?</releases>', f'<releases>\n    <release version="{plain}"/>\n  </releases>', m, flags=re.S)
    meta.write_text(m)
print(f"version {plain}")
