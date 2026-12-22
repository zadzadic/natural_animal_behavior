#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
: "${VINTAGE_STORY:?Set VINTAGE_STORY to the game installation directory}"
test -f "$VINTAGE_STORY/VintagestoryAPI.dll"
dotnet build -c Release -o build
mkdir -p dist
python3 - <<'PY'
from zipfile import ZipFile, ZIP_DEFLATED
from pathlib import Path
with ZipFile('dist/naturalanimalbehavior-0.10.0.zip','w',ZIP_DEFLATED) as z:
 z.write('modinfo.json'); z.write('build/NaturalAnimalBehavior.dll','NaturalAnimalBehavior.dll')
 for p in Path('assets').rglob('*'):
  if p.is_file(): z.write(p)
PY