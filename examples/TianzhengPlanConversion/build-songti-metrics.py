"""Build a local SongTi outline metrics table from the installed font."""
import argparse
import json
from pathlib import Path

from fontTools.ttLib import TTFont

parser = argparse.ArgumentParser()
parser.add_argument("font", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
font = TTFont(args.font, fontNumber=0)
out = {}
for code, name in font.getBestCmap().items():
    if code > 0xFFFF:
        continue
    glyph = font["glyf"][name]
    advance = font["hmtx"][name][0]
    out[str(code)] = [advance, glyph.xMin, glyph.xMax, glyph.yMin, glyph.yMax] if glyph.numberOfContours else [advance]
args.output.write_text(json.dumps(out, separators=(",", ":")), encoding="utf-8")
