#!/usr/bin/env bash
# Regenerate the user guide's figures and export each to PNG and SVG (needs drawio and xvfb-run).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="$here/../../docs/images"
python3 "$here/gen_guide_figures.py" "$out"
for f in "$out"/*.drawio; do
  xvfb-run -a drawio --export --format png --scale 1.5 --border 20 --output "${f%.drawio}.png" "$f" 2>&1 | grep -- "->" || true
  xvfb-run -a drawio --export --format svg --border 20 --output "${f%.drawio}.svg" "$f" 2>&1 | grep -- "->" || true
done
