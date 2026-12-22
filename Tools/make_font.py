"""Makes the rounded font of the interface out of Inter (SIL Open Font License, see UI/Fonts/OFL.txt).

Usage: python make_font.py Inter-SemiBold.ttf out.ttf
Every corner of every letter is replaced by a curve, and the strokes get a little thicker. Hinting is dropped, spacing stays as it was.
"""
import math
import struct
import sys

SRC, OUT = sys.argv[1:3]
ROUND, INSIDE, SMALLER, HEAVIER, NAME = .062, .012, 1.07, .011, "Beach Rounded"
data = open(SRC, "rb").read()
u = lambda f, o, d=data: struct.unpack_from(">" + f, d, o)
tables = {}
for i in range(u("H", 4)[0]):
    tag, _, off, size = u("4sIII", 12 + 16 * i)
    tables[tag.decode()] = data[off:off + size]
head, maxp = bytearray(tables["head"]), bytearray(tables["maxp"])
em, count = u("H", 18, head)[0], u("H", 4, maxp)[0]
loca = u(f"{count + 1}{'I' if u('h', 50, head)[0] else 'H'}", 0, tables["loca"])
if not u("h", 50, head)[0]: loca = [q * 2 for q in loca]
glyf = tables["glyf"]
lerp = lambda a, b, t: (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def split(s, t0, t1):
    """The middle part of a line (a, b) or a curve (a, c, b)."""
    if len(s) == 2: return lerp(*s, t0), lerp(*s, t1)
    at = lambda t: lerp(lerp(s[0], s[1], t), lerp(s[1], s[2], t), t)
    return at(t0), lerp(lerp(s[0], s[1], t0), lerp(s[1], s[2], t0), t1), at(t1)


def rounded(pts):
    """pts: (x, y, on). Gives the same contour back with soft corners."""
    full = []
    for i, p in enumerate(pts):
        q = pts[i - 1]
        if not p[2] and not q[2]: full.append(((p[0] + q[0]) / 2, (p[1] + q[1]) / 2, 1))
        full.append(p)
    start = next((i for i, p in enumerate(full) if p[2]), None)
    if start is None or len(full) < 3: return pts
    full = full[start:] + full[:start + 1]
    segs, i = [], 0
    while i < len(full) - 1:
        n = 1 if full[i + 1][2] else 2
        s = tuple(p[:2] for p in full[i:i + n + 1])
        if math.dist(s[0], s[-1]) > .5: segs.append(s)
        i += n
    if len(segs) < 2: return pts
    size = [sum(math.dist(a, b) for a, b in zip(s, s[1:])) for s in segs]
    cut = []                                # how much is cut off around the start of each segment
    for i, s in enumerate(segs):
        p = segs[i - 1]
        a, b = (p[-1][0] - p[-2][0], p[-1][1] - p[-2][1]), (s[1][0] - s[0][0], s[1][1] - s[0][1])
        turn = math.atan2(a[0] * b[1] - a[1] * b[0], a[0] * b[0] + a[1] * b[1])
        r = 0 if abs(turn) < .45 else (ROUND if turn < 0 else INSIDE) * em
        cut.append(min(r, size[i] * .46, size[i - 1] * .46))
    out = []
    for i, s in enumerate(segs):
        j = (i + 1) % len(segs)
        m = split(s, cut[i] / size[i], 1 - cut[j] / size[i])
        out.append((*m[0], 1))
        if len(m) == 3: out.append((*m[1], 0))
        if cut[j]:
            out.append((*m[-1], 1))
            out.append((*s[-1], 0))
    return out


def heavier(s):
    """Every point a little outwards. The ink is on the right of the line, so outwards is left."""
    s = [p for i, p in enumerate(s) if math.dist(p[:2], s[i - 1][:2]) > .5]
    out = []
    for i, p in enumerate(s):
        a, b = s[i - 1], s[(i + 1) % len(s)]
        u1, u2 = math.dist(a[:2], p[:2]), math.dist(p[:2], b[:2])
        dx, dy = (p[0] - a[0]) / u1 + (b[0] - p[0]) / u2, (p[1] - a[1]) / u1 + (b[1] - p[1]) / u2
        n = math.hypot(dx, dy) or 1
        k = HEAVIER * em * min(1.4, 2 / max(n, .5))
        out.append((p[0] - dy / n * k, p[1] + dx / n * k, p[2]))
    return out


new, places, most, parts = bytearray(), [0], 0, 0
for g in range(count):
    raw = glyf[loca[g]:loca[g + 1]]
    if raw and u("h", 0, raw)[0] > 0:
        n = u("h", 0, raw)[0]
        ends = u(f"{n}H", 10, raw)
        o = 10 + 2 * n
        o += 2 + u("H", o, raw)[0]
        flags = []
        while len(flags) <= ends[-1]:
            f = raw[o]; o += 1
            flags.append(f)
            if f & 8: flags += [f] * raw[o]; o += 1
        axes = []
        for short, same in ((2, 16), (4, 32)):
            v, line = 0, []
            for f in flags:
                if f & short: v += raw[o] if f & same else -raw[o]; o += 1
                elif not f & same: v += u("h", o, raw)[0]; o += 2
                line.append(v)
            axes.append(line)
        pts = [(x, y, f & 1) for x, y, f in zip(*axes, flags)]
        shapes = [heavier(rounded(pts[a:b + 1])) for a, b in zip((0, *(e + 1 for e in ends)), ends)]
        all_ = [(round(x), round(y), on) for s in shapes for x, y, on in s]
        most, parts = max(most, len(all_)), max(parts, n)
        stops, k = [], -1
        for s in shapes: k += len(s); stops.append(k)
        xs, ys = [p[0] for p in all_], [p[1] for p in all_]
        step = lambda v: [b - a for a, b in zip([0] + v, v)]
        raw = struct.pack(f">5h{n}HH", n, min(xs), min(ys), max(xs), max(ys), *stops, 0) + bytes(p[2] for p in all_) + struct.pack(f">{2 * len(all_)}h", *step(xs), *step(ys))
    new += raw + b"\0" * (-len(raw) % 4)
    places.append(len(new))

struct.pack_into(">H", head, 18, round(em * SMALLER))
struct.pack_into(">h", head, 50, 1)
struct.pack_into(">I", head, 8, 0)
struct.pack_into(">HH", maxp, 6, most, parts)
struct.pack_into(">H", maxp, 26, 0)
words = {1: NAME, 2: "Regular", 3: NAME + " 1.0", 4: NAME, 5: "Version 1.0", 6: NAME.replace(" ", ""), 0: "Based on Inter, Copyright 2016 The Inter Project Authors", 13: "SIL Open Font License, Version 1.1"}
text, rows = b"", b""
for k in sorted(words):
    w = words[k].encode("utf-16-be")
    rows += struct.pack(">6H", 3, 1, 0x409, k, len(w), len(text))
    text += w
names = struct.pack(">3H", 0, len(words), 6 + len(rows)) + rows + text
keep = {t: bytes(tables[t]) for t in ("OS/2", "cmap", "hhea", "hmtx", "post", "kern", "GDEF", "GPOS", "GSUB") if t in tables}
keep |= {"glyf": bytes(new), "loca": struct.pack(f">{count + 1}I", *places), "head": bytes(head), "maxp": bytes(maxp), "name": names}
total = lambda b: sum(struct.unpack(f">{(len(b) + 3) // 4}I", b + b"\0" * (-len(b) % 4))) & 0xFFFFFFFF
power = int(math.log2(len(keep)))
top = struct.pack(">IHHHH", 0x10000, len(keep), 16 << power, power, len(keep) * 16 - (16 << power))
at, rows, body = 12 + 16 * len(keep), b"", b""
where = 0
for t in sorted(keep):
    b = keep[t]
    if t == "head": where = at + len(body)
    rows += struct.pack(">4s3I", t.encode(), total(b), at + len(body), len(b))
    body += b + b"\0" * (-len(b) % 4)
font = bytearray(top + rows + body)
struct.pack_into(">I", font, where + 8, (0xB1B0AFBA - total(bytes(font))) & 0xFFFFFFFF)
open(OUT, "wb").write(font)
print("FONT", count, "letters,", len(font) // 1024, "KB, most points", most)
