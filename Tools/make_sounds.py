"""Placeholder sounds and a short beach tune, made from formulas.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_sounds.py -- <wav_dir>
"""
import os
import sys
import wave

import numpy as np

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
os.makedirs(OUT, exist_ok=True)
R = 44100
rng = np.random.default_rng(12)
T = lambda s: np.arange(int(s * R)) / R


def save(name, x, peak=.8):
    x = np.asarray(x, float)
    x = x / max(1e-9, np.abs(x).max()) * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(R)
        f.writeframes((x * 32767).astype("<i2").tobytes())
    print("SOUND", name, round(len(x) / R, 2))


def band(x, lo, hi):
    """Keeps only the frequencies in between, with soft shoulders."""
    s, f = np.fft.rfft(x), np.fft.rfftfreq(len(x), 1 / R)
    s *= 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    return np.fft.irfft(s, len(x))


noise = lambda s: rng.standard_normal(int(s * R))


def loop(x, fade=.5):
    """The end melts into the beginning."""
    n = int(fade * R)
    k = np.sin(np.linspace(0, np.pi / 2, n))
    y = x[:-n].copy()
    y[:n] = y[:n] * k + x[-n:] * k[::-1]
    return y


def sizzle(s=4.5):
    x = band(noise(s), 2500, 9000) * .35
    pops = np.zeros(int(s * R))
    for at in rng.uniform(0, s - .05, 260):
        i, n = int(at * R), int(rng.uniform(.002, .012) * R)
        pops[i:i + n] += rng.standard_normal(n) * np.exp(-np.linspace(0, 6, n)) * rng.uniform(.3, 1.6)
    return loop(x * (1 + .25 * np.sin(T(s) * 5.1)) + band(pops, 900, 7000))


def pour(s=3.5):
    t = T(s)
    x = band(noise(s), 500, 3800) * .7
    for at in rng.uniform(0, s - .1, 90):
        i, n = int(at * R), int(rng.uniform(.02, .05) * R)
        f = rng.uniform(380, 1000)
        u = np.arange(n) / R
        x[i:i + n] += np.sin(2 * np.pi * (f * u + f * 5 * u * u)) * np.exp(-u * 70) * .8
    return loop(x * (1 + .15 * np.sin(t * 11)))


def sea(s=13):
    t = T(s)
    swell = .35 + .65 * (np.sin(2 * np.pi * t / 6) * .5 + .5) ** 2
    return loop(band(noise(s), 120, 900) * swell + band(noise(s), 900, 5000) * swell ** 2 * .35, 1)


def tone(f, s, decay, harmonics=(1, .35, .12), slide=0):
    t = T(s)
    ph = 2 * np.pi * (f * t + slide * t * t / 2)
    return sum(a * np.sin(ph * (i + 1)) * np.exp(-t * decay * (1 + i * .8)) for i, a in enumerate(harmonics)) * np.minimum(1, t * 400)


def after(*parts):
    """(start, sound) pairs mixed together."""
    n = max(int(a * R) + len(x) for a, x in parts)
    y = np.zeros(n)
    for a, x in parts:
        y[int(a * R):int(a * R) + len(x)] += x
    return y


wood = lambda f, s=.16: tone(f, s, 38, (1, .5, .3)) + band(noise(s), 300, 2500) * np.exp(-T(s) * 90) * .5
note = lambda m: 440 * 2 ** ((m - 69) / 12)
bellish = lambda m, s=.9, d=5: tone(note(m), s, d, (1, 0, .32, .08, .1))


def pluck(m, s=1.6, bright=.5):
    """Plucked string: a burst of noise going round in a loop that slowly softens it."""
    n = int(R / note(m))
    buf = rng.uniform(-1, 1, n)
    for _ in range(int(3 - bright * 2)):
        buf = (buf + np.roll(buf, 1)) / 2
    out = np.empty((int(s * R) // n + 2) * n)
    for i in range(len(out) // n):
        out[i * n:(i + 1) * n] = buf
        buf = .997 * (.5 * buf + .5 * np.roll(buf, 1))
    out = out[:int(s * R)]
    return out * np.minimum(1, (s - T(s)[:len(out)]) * 12)


def tune():
    """Sixteen easy bars, strummed like a ukulele, with a little mallet melody."""
    beat = 60 / 104
    chords = [(60, 64, 67, 72), (57, 60, 64, 69), (53, 57, 60, 69), (55, 59, 62, 67)] * 2 + [(53, 57, 60, 69), (55, 59, 62, 67), (60, 64, 67, 72), (57, 60, 64, 69), (53, 57, 60, 69), (55, 59, 62, 67), (60, 64, 67, 72), (60, 64, 67, 72)]
    total = int(16 * 4 * beat * R)
    y = np.zeros(total + R * 3)

    def put(at, x, g):
        i = int(at * R)
        y[i:i + len(x)] += x * g
    strums = [(0, 1), (1, .7), (1.5, .55), (2.5, .6), (3, .75), (3.5, .5)]
    for bar, ch in enumerate(chords):
        for k, (b, g) in enumerate(strums):
            for i, m in enumerate(ch if k % 2 == 0 else ch[::-1]):
                put((bar * 4 + b) * beat + i * .013 + rng.uniform(0, .004), pluck(m, 1.1, .45), .2 * g)
        for b in (0, 2):
            put((bar * 4 + b) * beat, tone(note(ch[0] - 24 if ch[0] > 55 else ch[0] - 12), .8, 5, (1, .3)), .5)
        for b in np.arange(0, 4, .5):
            put((bar * 4 + b) * beat, band(noise(.06), 5000, 12000) * np.exp(-T(.06) * 70), .05 if b % 1 else .09)
    melody = [(0, 76), (1.5, 79), (2.5, 76), (4, 72), (5.5, 76), (6.5, 72), (8, 69), (9, 72), (10, 77), (11, 76), (12, 74), (13.5, 71), (14.5, 74)]
    melody += [(b + 16, m) for b, m in melody[:-3]] + [(28, 79), (29.5, 77), (30.5, 74)]
    melody += [(32, 81), (33.5, 77), (35, 76), (36, 74), (37.5, 79), (40, 76), (41.5, 72), (44, 76), (45, 72), (48, 77), (49, 76), (50.5, 72), (52, 74), (53, 79), (54.5, 74), (56, 72)]
    for b, m in melody:
        put(b * beat, tone(note(m), .7, 7, (1, .05, .0, .22)), .3)
    y[:len(y) - total] += y[total:]          # the last notes ring over the start
    return y[:total]


save("sizzle", sizzle(), .6)
save("pour", pour(), .6)
save("sea", sea(), .5)
save("music", tune(), .7)
save("pick", tone(520, .12, 34, (1, .3), 2600), .5)
save("place", wood(190), .7)
save("snap", after((0, wood(330, .12)), (.03, tone(880, .12, 30) * .4)), .6)
save("cup", tone(1650, .22, 24, (1, .5, .4)) + wood(620, .22) * .4, .5)
save("click", wood(760, .08), .5)
save("hover", wood(1150, .05), .25)
save("accept", after((0, bellish(76, .5, 8)), (.09, bellish(83, .9, 6))), .6)
save("served", after((0, bellish(72, .5, 8)), (.08, bellish(76, .5, 8)), (.16, bellish(84, 1, 5))), .6)
save("done", after((0, bellish(72, .4, 9)), (.1, bellish(76, .4, 9)), (.2, bellish(79, .4, 9)), (.3, bellish(84, 1.1, 4))), .6)
save("no", after((0, tone(196, .16, 16, (1, .6, .4))), (.13, tone(155, .24, 12, (1, .6, .4)))), .5)
save("bell", after((0, bellish(91, 1.4, 4)), (.16, bellish(91, 1.4, 4) * .7)), .45)
save("rope", after((0, band(noise(.35), 500, 3000) * np.sin(np.linspace(0, np.pi, int(.35 * R))) * .6), (.3, wood(260))), .6)
save("bite", after((0, band(noise(.09), 700, 5000) * np.exp(-T(.09) * 35)), (.05, band(noise(.08), 400, 2600) * np.exp(-T(.08) * 40) * .6)), .5)
save("sip", band(noise(.45), 900, 3600) * np.sin(np.linspace(0, np.pi, int(.45 * R))) ** 2 * (1 + .6 * np.sin(T(.45) * 190)), .3)
save("trash", after((0, band(noise(.18), 300, 2400) * np.exp(-T(.18) * 18) * .5), (.12, wood(150, .2)), (.34, tone(930, .25, 22, (1, .6, .45)) * .45 + wood(310, .25) * .6)), .6)

# ---------------------------------------------------------------- coffee and sauces
def grind(s=3.5):
    t = T(s)
    motor = sum(np.sin(2 * np.pi * 118 * k * t + k) / k for k in range(1, 9))
    beans = np.zeros(len(t))
    for at in rng.uniform(0, s - .05, 420):
        i, n = int(at * R), int(rng.uniform(.004, .016) * R)
        beans[i:i + n] += rng.standard_normal(n) * np.exp(-np.linspace(0, 5, n)) * rng.uniform(.4, 1.8)
    return loop(motor * .22 + band(noise(s), 900, 6500) * .5 * (1 + .3 * np.sin(2 * np.pi * 23 * t)) + band(beans, 600, 5200) * .8)


def brew(s=3.5):
    t = T(s)
    pump = sum(np.sin(2 * np.pi * 50 * k * t) / k for k in (1, 2, 3, 4, 6)) * (1 + .25 * np.sin(2 * np.pi * 3.1 * t))
    return loop(pump * .35 + band(noise(s), 1800, 7000) * .22 + band(noise(s), 300, 1400) * .35)


save("grind", grind(), .6)
save("brew", brew(), .55)
save("lock", after((0, tone(310, .12, 34, (1, .5, .4)) + wood(240, .12)), (.07, tone(720, .18, 26, (1, .6, .5)) * .6)), .6)
save("squeeze", band(noise(.42), 250, 1500) * np.sin(np.linspace(0, np.pi, int(.42 * R))) * (1 + .8 * np.sin(2 * np.pi * np.linspace(16, 42, int(.42 * R)) * T(.42))), .5)

def rustle(s=.2):
    y = np.zeros(int(s * R))
    for at in rng.uniform(0, s - .05, 7):
        i, n = int(at * R), int(rng.uniform(.01, .03) * R)
        y[i:i + n] += rng.standard_normal(n) * np.exp(-np.linspace(0, 6, n)) * rng.uniform(.4, 1)
    return band(y, 900, 5200)


save("fries", rustle(), .45)
save("basket", after((0, tone(540, .16, 28, (1, .7, .5, .4)) * .6 + wood(300, .16) * .4), (.05, tone(1180, .2, 24, (1, .5, .4)) * .35)), .55)

# ---------------------------------------------------------------- plates and washing up
def smash(s=.7):
    """A crack, and then pieces that go on ringing as they jump about."""
    y = np.zeros(int(s * R))
    n = int(.09 * R)
    y[:n] += band(rng.standard_normal(n), 900, 9000) * np.exp(-np.linspace(0, 7, n)) * 2.2
    for at in np.concatenate([rng.uniform(0, .06, 8), rng.uniform(.08, .42, 9)]):
        x = tone(rng.uniform(1700, 4600), .2, rng.uniform(26, 48), (1, .6, .45, .3)) * rng.uniform(.15, .5) * np.exp(-at * 3)
        i = int(at * R)
        y[i:i + len(x)] += x[:len(y) - i]
    return y


def spray(s=3):
    t = T(s)
    return loop(band(noise(s), 1400, 8500) * (.8 + .12 * np.sin(2 * np.pi * 13 * t)) + band(noise(s), 250, 900) * .5)


save("break", smash(), .65)
save("spray", spray(), .45)
t = T(.3)
save("squeak", after((0, np.sin(2 * np.pi * (1250 * t + 2300 * t * t)) * np.sin(np.linspace(0, np.pi, len(t))) ** 2 * (1 + .5 * np.sin(2 * np.pi * 70 * t))), (.2, bellish(88, .7, 6) * .7), (.28, bellish(93, .8, 6) * .6)), .4)
t = T(.11)
save("bubble", np.sin(2 * np.pi * (520 * t + 3800 * t * t)) * np.exp(-t * 26) * np.minimum(1, t * 500), .45)

# ---------------------------------------------------------------- money and the computer
save("cash", after((0, wood(210, .12) * .7), (.05, band(noise(.09), 1500, 7000) * np.linspace(1, 0, int(.09 * R)) * .35), (.13, bellish(93, .9, 7)), (.2, bellish(100, 1, 6) * .8)), .5)
save("boot", after((0, bellish(67, 1.1, 4) * .6), (.16, bellish(74, 1.1, 4) * .6), (.32, bellish(79, 1.4, 3.2) * .7)), .35)

# ---------------------------------------------------------------- shopping
save("box", after((0, band(noise(.16), 140, 1500) * np.exp(-T(.16) * 26)), (.05, band(noise(.22), 900, 5200) * np.sin(np.linspace(0, np.pi, int(.22 * R))) ** 2 * .28), (.02, wood(120, .14) * .5)), .6)
save("keg", after((0, tone(196, .55, 9, (1, .6, .5, .35))), (0, wood(95, .2) * .8), (.11, tone(205, .4, 12, (1, .5, .4)) * .35)), .65)
t = T(.2)
toot = (np.sign(np.sin(2 * np.pi * 392 * t)) * .5 + np.sin(2 * np.pi * 494 * t)) * np.minimum(1, np.minimum(t * 90, (.2 - t) * 60))
save("horn", after((0, band(toot, 250, 2600)), (.28, band(toot, 250, 2600))), .4)
t = T(3)
save("engine", loop(sum(np.sin(2 * np.pi * 34 * k * t + k * k) / k for k in range(1, 12)) * (1 + .3 * np.sin(2 * np.pi * 17 * t)) + band(noise(3), 60, 500) * .5), .6)
drops = np.zeros(int(9 * R))
for at in rng.uniform(0, 8.9, 2600):
    i, n = int(at * R), int(rng.uniform(.003, .02) * R)
    drops[i:i + n] += rng.standard_normal(n) * np.exp(-np.linspace(0, 6, n)) * rng.uniform(.2, 1.5)
save("rain", loop(band(noise(9), 900, 7500) * .5 + band(noise(9), 150, 700) * .25 + band(drops, 1200, 6500) * .9, 1), .5)
print("DONE")
