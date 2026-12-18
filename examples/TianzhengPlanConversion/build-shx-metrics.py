"""Extract horizontal stroke metrics for the installed CAD shape fonts."""
import argparse
import json
import struct
from pathlib import Path

from ezdxf.fonts.shapefile import GlyphCache, shx_load
from ezdxf.path import bbox


def latin_metrics(path):
    font = GlyphCache(shx_load(path.read_bytes()))
    result = {}
    for code in range(32, 127):
        paths = [part for glyph in font.get_text_glyph_paths(chr(code), 1, 1)
                 for part in glyph.sub_paths() if len(part)]
        advance = font.get_advance_width(code) * font.get_scaling_factor(1)
        box = bbox(paths, fast=False)
        result[str(code)] = [advance, box.extmin.x, box.extmax.x] if paths else [advance]
    return result


def bigfont_bounds(commands):
    # HZTXT wraps each outline with calls to its origin setup and reset shapes.
    if not commands.startswith(b"0\x00\x07\x01"):
        return None
    x = y = 0
    points = []
    pen_down = False
    i = 4
    while i < len(commands):
        opcode = commands[i]
        i += 1
        if opcode == 0 or opcode == 7:
            break
        if opcode in (1, 2):
            pen_down = opcode == 1
            continue
        if opcode not in (8, 9):
            return None
        while i + 2 <= len(commands):
            dx, dy = struct.unpack_from("bb", commands, i)
            i += 2
            if opcode == 9 and (dx, dy) == (0, 0):
                break
            if pen_down and (dx or dy):
                points.extend(((x, y), (x + dx, y + dy)))
            x += dx
            y += dy
            if opcode == 8:
                break
    return (min(x for x, _ in points), max(x for x, _ in points), min(y for _, y in points)) if points else None


def bigfont_metrics(path):
    data = path.read_bytes()
    magic = b"AutoCAD-86 bigfont 1.0\r\n\x1a"
    if not data.startswith(magic):
        raise ValueError("Expected an AutoCAD 1.0 Big Font")
    _, count, ranges = struct.unpack_from("<HHH", data, len(magic))
    table = len(magic) + 6 + ranges * 4
    _, length, offset = struct.unpack_from("<HHI", data, table)
    header = data[offset:offset + length]
    em = header[header.index(0) + 1]
    if not em:
        raise ValueError("Missing Big Font height")
    result = {}
    for i in range(1, count):
        code, length, offset = struct.unpack_from("<HHI", data, table + i * 8)
        try:
            char = code.to_bytes(2, "big").decode("gbk")
        except UnicodeDecodeError:
            continue
        if len(char) != 1:
            continue
        bounds = bigfont_bounds(data[offset:offset + length])
        if bounds is not None:
            result[str(ord(char))] = [1, bounds[0] / em, bounds[1] / em, bounds[2] / em]
    return result


parser = argparse.ArgumentParser()
parser.add_argument("complex", type=Path)
parser.add_argument("romans", type=Path)
parser.add_argument("hztxt", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
data = {
    "COMPLEX": latin_metrics(args.complex),
    "ROMANS": latin_metrics(args.romans) | bigfont_metrics(args.hztxt),
}
args.output.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")
