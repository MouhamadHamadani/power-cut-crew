"""Procedural placeholder audio for Power Cut Crew (ours: no license, no attribution).

    python tools/audio-synth/synth.py                 # writes into Assets/_Project/Audio
    python tools/audio-synth/synth.py --out some/dir  # anywhere else
    python tools/audio-synth/synth.py --check         # self-check: loops are seamless, nothing clips, nothing is silent

Everything is deterministic (fixed seeds), 16-bit mono WAV. Loops are periodic by construction: noise is shaped in the
frequency domain (so it repeats exactly) and every tone has a whole number of cycles in the loop.
Nobody has listened to these on purpose: they are placeholders until the real recordings in docs/MISSING_ASSETS.md arrive.
"""
import argparse
import os
import wave

import numpy as np

SR = 44100      # one-shots and short loops
SR_BED = 32000  # ambience and music (long loops, darker material)
TAU = 2 * np.pi


# ---------- helpers ----------

def t_axis(seconds, sr=SR):
    return np.arange(int(round(seconds * sr))) / sr


def shaped_noise(seconds, gain, seed, sr=SR):
    """White noise filtered by gain(frequencies): exactly periodic over its own length."""
    n = int(round(seconds * sr))
    rng = np.random.default_rng(seed)
    spec = np.fft.rfft(rng.standard_normal(n))
    spec *= gain(np.fft.rfftfreq(n, 1 / sr))
    out = np.fft.irfft(spec, n)
    return out / (np.max(np.abs(out)) + 1e-9)


def band(lo, hi, soft=0.25):
    """A band-pass gain curve with soft shoulders (log-frequency)."""
    def g(f):
        f = np.maximum(f, 1e-3)
        up = 1 / (1 + (lo / f) ** (2 / soft))
        down = 1 / (1 + (f / hi) ** (2 / soft))
        return up * down
    return g


def lowpass(hi, soft=0.25):
    return lambda f: 1 / (1 + (np.maximum(f, 1e-3) / hi) ** (2 / soft))


def highpass(lo, soft=0.25):
    return lambda f: 1 / (1 + (lo / np.maximum(f, 1e-3)) ** (2 / soft))


def filt(x, gain, sr=SR):
    """Filter a one-shot (padded so the periodic FFT does not wrap the tail into the start)."""
    n = len(x)
    padded = np.concatenate([x, np.zeros(n)])
    spec = np.fft.rfft(padded) * gain(np.fft.rfftfreq(len(padded), 1 / sr))
    return np.fft.irfft(spec, len(padded))[:n]


def decay(t, tau):
    return np.exp(-t / tau)


def fade(x, a=0.005, r=0.02, sr=SR):
    """Short attack / release so a one-shot never starts or ends on a click."""
    n = len(x)
    na, nr = min(n // 2, int(a * sr)), min(n // 2, int(r * sr))
    env = np.ones(n)
    if na > 0:
        env[:na] = np.linspace(0, 1, na)
    if nr > 0:
        env[-nr:] = np.linspace(1, 0, nr)
    return x * env


def sweep(f0, f1, seconds, sr=SR, curve=1.0):
    """Phase of a tone gliding from f0 to f1."""
    t = t_axis(seconds, sr)
    k = (t / seconds) ** curve
    freq = f0 + (f1 - f0) * k
    return TAU * np.cumsum(freq) / sr


def norm(x, peak=0.89):
    return x * (peak / (np.max(np.abs(x)) + 1e-9))


def bell(freq, seconds, tau, sr=SR, partials=((1, 1.0), (2.76, 0.45), (5.4, 0.25))):
    t = t_axis(seconds, sr)
    out = np.zeros_like(t)
    for mult, amp in partials:
        out += amp * np.sin(TAU * freq * mult * t) * decay(t, tau / mult ** 0.5)
    return out


def pluck(freq, seconds, sr=SR_BED, seed=0, damp=0.996):
    """Karplus-Strong string (an oud-ish pluck)."""
    n = int(round(seconds * sr))
    period = max(2, int(round(sr / freq)))
    rng = np.random.default_rng(seed)
    buf = rng.uniform(-1, 1, period)
    out = np.empty(n)
    for i in range(n):
        j = i % period
        out[i] = buf[j]
        buf[j] = damp * 0.5 * (buf[j] + buf[(j + 1) % period])
    return out


def place(dst, src, at, sr, wrap=False):
    """Mix src into dst starting at second `at`; with wrap the tail goes round to the start (seamless loops)."""
    i = int(round(at * sr))
    n = len(dst)
    if wrap:
        idx = (i + np.arange(len(src))) % n
        np.add.at(dst, idx, src)
    else:
        m = min(len(src), n - i)
        if m > 0:
            dst[i:i + m] += src[:m]


def impulses(seconds, rate, seed, sr=SR):
    """Random clicks, about `rate` per second."""
    rng = np.random.default_rng(seed)
    n = int(round(seconds * sr))
    out = np.zeros(n)
    count = max(1, int(seconds * rate))
    out[rng.integers(0, n, count)] = rng.uniform(0.4, 1.0, count) * rng.choice([-1, 1], count)
    return out


# ---------- generator ----------

def gen_loop():
    """Seamless 4 s idle: a 25 Hz firing pulse, low harmonics, and band noise breathing with the pistons."""
    s = 4.0
    t = t_axis(s)
    fire = 25.0
    tone = sum(a * np.sin(TAU * fire * k * t + p) for k, a, p in
               [(1, 0.55, 0.0), (2, 1.0, 0.4), (3, 0.5, 1.1), (4, 0.6, 2.0), (6, 0.3, 0.7), (8, 0.2, 2.6), (12, 0.1, 1.9)])
    pulse = np.maximum(0, np.sin(TAU * fire * t)) ** 6                       # the piston thump
    breath = 0.35 + 0.65 * np.maximum(0, np.sin(TAU * fire * t + 0.6)) ** 2
    hiss = shaped_noise(s, band(250, 2400), 11) * breath
    clatter = shaped_noise(s, band(1800, 5200), 12) * pulse * 0.5
    wobble = 1 + 0.06 * np.sin(TAU * 0.5 * t) + 0.04 * np.sin(TAU * 1.25 * t)   # whole cycles in 4 s
    return norm((tone * 0.5 + pulse * 0.6 + hiss * 0.45 + clatter) * wobble, 0.8)


def gen_rattle_loop():
    s = 2.0
    t = t_axis(s)
    gate = (np.sin(TAU * 12.5 * t) > 0.2) * (0.6 + 0.4 * np.sin(TAU * 3.5 * t))
    return norm(shaped_noise(s, band(1500, 4500), 21) * gate + 0.3 * shaped_noise(s, band(600, 1200), 22), 0.6)


def gen_pull(seed):
    s = 0.55
    t = t_axis(s)
    ratchet = np.sign(np.sin(sweep(40, 150, s) * 1.0)) * decay(t, 0.25)
    whirr = filt(np.random.default_rng(seed).standard_normal(len(t)), band(300, 1800)) * np.sin(np.pi * t / s) ** 2
    return fade(norm(filt(ratchet, band(200, 3000)) * 0.6 + whirr * 0.25, 0.75))


def gen_start():
    s = 1.9
    t = t_axis(s)
    out = np.zeros_like(t)
    place(out, gen_pull(31) * 0.9, 0.0, SR)
    for k, at in enumerate([0.45, 0.62, 0.76]):      # coughs before it catches
        c = t_axis(0.16)
        place(out, (np.sin(sweep(90, 50, 0.16)) + 0.5 * np.random.default_rng(40 + k).standard_normal(len(c))) * decay(c, 0.05) * 0.8, at, SR)
    run = t_axis(1.0)
    ph = sweep(12, 25, 1.0, curve=0.5)
    engine = (np.sin(ph) * 0.5 + np.sin(2 * ph) + 0.6 * np.sin(4 * ph)) * np.minimum(1, run / 0.5)
    engine += 0.4 * filt(np.random.default_rng(45).standard_normal(len(run)), band(250, 2400)) * np.minimum(1, run / 0.5)
    place(out, engine * 0.5, 0.88, SR)
    return fade(norm(out, 0.85), r=0.25)


def gen_sputter(seed):
    s = 0.5
    t = t_axis(s)
    thump = np.sin(sweep(70, 35, s)) * decay(t, 0.12)
    puff = filt(np.random.default_rng(seed).standard_normal(len(t)), band(150, 900)) * decay(t, 0.18)
    return fade(norm(thump + puff * 0.8, 0.85))


def gen_stop():
    s = 1.6
    t = t_axis(s)
    ph = sweep(25, 5, s, curve=0.7)
    env = decay(t, 0.7)
    engine = (np.sin(ph) * 0.5 + np.sin(2 * ph) + 0.6 * np.sin(4 * ph)) * env
    noise = filt(np.random.default_rng(51).standard_normal(len(t)), band(200, 1500)) * env * 0.4
    return fade(norm(engine + noise, 0.8), r=0.2)


def gen_overheat():
    s = 0.9
    t = t_axis(s)
    tone = np.where(t < 0.42, 880.0, 660.0)
    ph = TAU * np.cumsum(tone) / SR
    gate = ((t % 0.45) < 0.36).astype(float)
    return fade(norm(filt(np.sign(np.sin(ph)) * gate, lowpass(3500)), 0.6))


# ---------- fuel, fire ----------

def fuel_pour_loop():
    s = 2.0
    t = t_axis(s)
    stream = shaped_noise(s, band(400, 3500), 61) * (0.7 + 0.3 * np.sin(TAU * 4 * t) * np.sin(TAU * 1.5 * t))
    out = stream * 0.6
    rng = np.random.default_rng(62)
    for _ in range(14):                              # glugs
        g = t_axis(0.09)
        f0 = rng.uniform(140, 380)
        place(out, np.sin(sweep(f0, f0 * 1.6, 0.09)) * np.sin(np.pi * g / 0.09) ** 2 * 0.5, rng.uniform(0, s), SR, wrap=True)
    return norm(out, 0.6)


def splash():
    s = 0.5
    t = t_axis(s)
    x = np.random.default_rng(65).standard_normal(len(t))
    return fade(norm(filt(x, band(300, 4000)) * decay(t, 0.12) + filt(x, lowpass(500)) * decay(t, 0.2) * 0.6, 0.7))


def fire_ignite():
    s = 0.9
    t = t_axis(s)
    x = np.random.default_rng(66).standard_normal(len(t))
    swell = np.sin(np.pi * np.minimum(1, t / 0.35) / 2) * decay(np.maximum(0, t - 0.35), 0.3)
    return fade(norm(filt(x, band(80, 1400)) * swell, 0.8))


def fire_loop():
    s = 3.0
    roar = shaped_noise(s, band(60, 700), 67) * 0.6
    crackle = filt(impulses(s, 28, 68), highpass(1500))
    crackle = np.roll(crackle, 0) * 1.4
    flutter = 0.75 + 0.25 * np.sin(TAU * (7 / 3) * t_axis(s)) * np.sin(TAU * (1 / 3) * t_axis(s))
    return norm(roar * flutter + crackle, 0.7)


def extinguisher_loop():
    s = 2.0
    return norm(shaped_noise(s, band(1200, 9000), 69) * (0.9 + 0.1 * np.sin(TAU * 9 * t_axis(s))), 0.6)


# ---------- breakdowns ----------

def belt_squeal(seed, s=0.9):
    t = t_axis(s)
    rng = np.random.default_rng(seed)
    f = 2300 + 500 * np.sin(TAU * rng.uniform(5, 9) * t) + 300 * np.sin(TAU * 0.9 * t + rng.uniform(0, 3))
    ph = TAU * np.cumsum(f) / SR
    tone = np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.25 * np.sin(3 * ph)
    grit = filt(rng.standard_normal(len(t)), band(2000, 6000)) * 0.3
    return fade(norm((tone + grit) * (0.6 + 0.4 * np.sin(TAU * 13 * t)), 0.6), a=0.03, r=0.1)


def belt_squeal_loop():
    s = 2.0
    t = t_axis(s)
    f = 2400 + 420 * np.sin(TAU * 6.5 * t) + 250 * np.sin(TAU * 1.0 * t)     # whole cycles in 2 s
    ph = TAU * np.cumsum(f - np.mean(f)) / SR + TAU * 2400 * t
    tone = np.sin(ph) + 0.5 * np.sin(2 * ph)
    return norm((tone + 0.3 * shaped_noise(s, band(2000, 6000), 72)) * (0.6 + 0.4 * np.sin(TAU * 13 * t)), 0.45)


def breaker_click(seed):
    s = 0.14
    t = t_axis(s)
    click = filt(np.random.default_rng(seed).standard_normal(len(t)), highpass(1800)) * decay(t, 0.008)
    thunk = np.sin(TAU * 130 * t) * decay(t, 0.03)
    return fade(norm(click + thunk * 0.8, 0.85), a=0.0005)


def breaker_buzz_loop():
    s = 2.0
    t = t_axis(s)
    saw = sum(np.sin(TAU * 100 * k * t) / k for k in range(1, 30))
    return norm(filt(saw, band(90, 2600)) * (0.8 + 0.2 * np.sin(TAU * 50 * t)) * (0.85 + 0.15 * np.sin(TAU * 3 * t)), 0.5)


def breaker_bang():
    s = 0.55
    t = t_axis(s)
    boom = np.sin(sweep(75, 38, s)) * decay(t, 0.14)
    crack = filt(np.random.default_rng(75).standard_normal(len(t)), highpass(900)) * decay(t, 0.02)
    return fade(norm(boom + crack * 0.9, 0.9), a=0.0005)


def spark(seed):
    s = 0.28
    t = t_axis(s)
    rng = np.random.default_rng(seed)
    crackle = filt(impulses(s, 220, seed), highpass(2500)) * decay(t, 0.09)
    zap = np.sign(np.sin(TAU * rng.uniform(90, 130) * t)) * filt(rng.standard_normal(len(t)), highpass(3000)) * decay(t, 0.05)
    return fade(norm(crackle + zap * 0.6, 0.8), a=0.0005)


def cough(seed):
    return gen_sputter(seed)


def fixed_ding():
    s = 0.8
    out = bell(880, s, 0.25) + 0.7 * np.concatenate([np.zeros(int(0.11 * SR)), bell(1320, s - 0.11, 0.3)[: int(s * SR) - int(0.11 * SR)]])
    return fade(norm(out, 0.7))


# ---------- cables ----------

def cable_sizzle(seed):
    s = 1.2
    t = t_axis(s)
    rng = np.random.default_rng(seed)
    hiss = filt(rng.standard_normal(len(t)), highpass(3500))
    crackle = filt(impulses(s, 60, seed + 1), highpass(2000)) * 2
    return fade(norm((hiss * (0.5 + 0.5 * rng.uniform(0, 1, len(t)) ** 4) + crackle) * np.sin(np.pi * t / s) ** 0.5, 0.6), a=0.05, r=0.3)


def cable_snap(seed):
    s = 0.32
    t = t_axis(s)
    crack = filt(np.random.default_rng(seed).standard_normal(len(t)), highpass(1200)) * decay(t, 0.015)
    twang = np.sin(sweep(1300, 180, s, curve=0.4)) * decay(t, 0.07)
    return fade(norm(crack + twang * 0.7, 0.9), a=0.0005)


def cable_creak(seed):
    s = 0.6
    t = t_axis(s)
    rng = np.random.default_rng(seed)
    f = rng.uniform(70, 110) * (1 + 0.5 * t / s)
    ph = TAU * np.cumsum(f) / SR
    stick = (np.sin(ph) > 0.7).astype(float)
    body = filt(stick * rng.uniform(0.6, 1.0, len(t)), band(300, 2200))
    return fade(norm(body * np.sin(np.pi * t / s), 0.65), a=0.03, r=0.1)


def cable_pop():
    s = 0.38
    t = t_axis(s)
    pop = np.sin(sweep(320, 70, s, curve=0.5)) * decay(t, 0.06)
    fizz = filt(np.random.default_rng(84).standard_normal(len(t)), highpass(2500)) * decay(t, 0.1) * 0.5
    return fade(norm(pop + fizz, 0.9), a=0.0005)


def plug_click(seed, f=420):
    s = 0.16
    t = t_axis(s)
    out = np.zeros_like(t)
    for at, amp in [(0.0, 1.0), (0.055, 0.7)]:
        c = t_axis(0.08)
        hit = filt(np.random.default_rng(seed).standard_normal(len(c)), band(900, 5000)) * decay(c, 0.006) + np.sin(TAU * f * c) * decay(c, 0.02) * 0.7
        place(out, hit * amp, at, SR)
    return fade(norm(out, 0.75), a=0.0005)


def pop_out():
    s = 0.34
    t = t_axis(s)
    boing = np.sin(sweep(520, 240, s) + 3 * np.sin(TAU * 28 * t)) * decay(t, 0.12)
    out = boing
    place(out, plug_click(88, 300)[: int(0.1 * SR)] * 0.8, 0.0, SR)
    return fade(norm(out, 0.8), a=0.0005)


# ---------- buildings, money, shift, UI ----------

def power_on():
    s = 0.55
    t = t_axis(s)
    hum = np.sin(sweep(110, 220, s, curve=0.5)) * np.minimum(1, t / 0.2) * decay(np.maximum(0, t - 0.2), 0.25)
    ding = np.concatenate([np.zeros(int(0.18 * SR)), bell(1568, s - 0.18, 0.18)[: len(t) - int(0.18 * SR)]])
    return fade(norm(hum * 0.6 + ding * 0.6, 0.6))


def power_lost():
    s = 0.6
    t = t_axis(s)
    ph = sweep(300, 55, s, curve=0.6)
    return fade(norm(filt(np.sin(ph) + 0.4 * np.sin(2 * ph), lowpass(1800)) * decay(t, 0.3), 0.6))


def payment(seed):
    s = 0.55
    rng = np.random.default_rng(seed)
    f = rng.choice([1318.5, 1396.9, 1568.0])
    out = bell(f, s, 0.12)
    place(out, bell(f * 1.5, s - 0.07, 0.2) * 0.8, 0.07, SR)
    place(out, filt(rng.standard_normal(int(0.03 * SR)), highpass(4000)) * 0.4, 0.0, SR)
    return fade(norm(out, 0.65))


def arpeggio(freqs, step, tau, total, gain=None):
    out = np.zeros(int(total * SR))
    for i, f in enumerate(freqs):
        note = bell(f, total - i * step, tau)
        place(out, note * (gain[i] if gain else 1.0), i * step, SR)
    return out


def upgrade_bought():
    return fade(norm(arpeggio([523.3, 659.3, 784.0, 1046.5], 0.09, 0.3, 1.0), 0.65))


def beep(freq, s):
    t = t_axis(s)
    return fade(norm(np.sin(TAU * freq * t) + 0.3 * np.sin(TAU * 2 * freq * t), 0.55), a=0.004, r=0.04)


def shift_start_stinger():
    s = 1.9
    t = t_axis(s)
    down = np.sin(sweep(440, 55, 1.2, curve=0.6))
    down = np.concatenate([down * decay(t_axis(1.2), 0.8), np.zeros(len(t) - len(down))])
    boom = np.zeros_like(t)
    b = t_axis(0.8)
    place(boom, np.sin(sweep(70, 36, 0.8)) * decay(b, 0.3), 1.0, SR)
    click = np.zeros_like(t)
    place(click, breaker_click(91), 0.98, SR)
    return fade(norm(filt(down, lowpass(2500)) * 0.6 + boom + click * 0.7, 0.85), r=0.2)


def shift_end_stinger():
    out = arpeggio([392.0, 523.3, 659.3, 784.0], 0.16, 0.6, 1.9)
    return fade(norm(out, 0.7), r=0.3)


def summary_good():
    out = arpeggio([523.3, 659.3, 784.0, 1046.5, 784.0, 1046.5, 1318.5], 0.14, 0.45, 2.3)
    return fade(norm(out, 0.7), r=0.3)


def summary_bad():
    s = 2.3
    out = np.zeros(int(s * SR))
    for i, f in enumerate([311.1, 293.7, 277.2, 207.7]):
        n = t_axis(0.75)
        wah = np.sin(TAU * f * n + 2.0 * np.sin(TAU * 5 * n)) * np.sin(np.pi * n / 0.75) ** 0.6
        place(out, filt(wah, lowpass(1400)), i * 0.5, SR)
    return fade(norm(out, 0.65), r=0.3)


def event_stinger():
    s = 1.5
    out = np.zeros(int(s * SR))
    for i, f in enumerate([349.2, 466.2, 349.2, 554.4]):
        n = t_axis(0.42)
        brass = sum(np.sin(TAU * f * k * n) / k for k in range(1, 7)) * np.minimum(1, n / 0.03) * decay(n, 0.35)
        place(out, brass, i * 0.3, SR)
    return fade(norm(filt(out, band(200, 3500)), 0.75), r=0.2)


def ui_tick(f0, f1, s):
    t = t_axis(s)
    return fade(norm(np.sin(sweep(f0, f1, s)) * decay(t, s / 2.5), 0.4), a=0.002, r=0.01)


def moment_blip():
    out = np.zeros(int(0.3 * SR))
    place(out, beep(1046.5, 0.09), 0.0, SR)
    place(out, beep(1568.0, 0.14), 0.1, SR)
    return fade(norm(out, 0.5))


# ---------- ambience and music (32 kHz) ----------

def amb_street():
    """12 s night bed: far traffic rumble, three distant generators, crickets."""
    s, sr = 12.0, SR_BED
    t = t_axis(s, sr)
    rumble = shaped_noise(s, lowpass(260), 101, sr) * (0.8 + 0.2 * np.sin(TAU * (1 / 12) * t))
    hums = sum(a * np.sin(TAU * f * t + p) * (1 + 0.15 * np.sin(TAU * w * t)) for f, a, p, w in
               [(48.0, 0.5, 0.0, 0.25), (51.5, 0.35, 1.0, 0.5), (73.0, 0.25, 2.0, 1 / 3), (96.0, 0.12, 0.5, 0.25), (103.0, 0.08, 1.7, 0.75)])
    crickets = np.zeros_like(t)
    for f, rate, amp, ph in [(4300.0, 17.0, 0.5, 0.0), (4750.0, 21.0, 0.35, 1.3), (5200.0, 13.0, 0.25, 2.1)]:
        chirp = (np.sin(TAU * rate * t + ph) > 0.55) * (np.sin(TAU * (rate / 8) * t + ph) > -0.2)
        crickets += amp * np.sin(TAU * f * t) * chirp * (0.6 + 0.4 * np.sin(TAU * (1 / 6) * t + ph))
    air = shaped_noise(s, band(700, 5000), 102, sr) * 0.05
    return norm(rumble * 0.55 + hums * 0.35 + crickets * 0.05 + air, 0.5)


def amb_blackout():
    """12 s blackout bed: every generator on the street is running."""
    s, sr = 12.0, SR_BED
    t = t_axis(s, sr)
    hums = np.zeros_like(t)
    rng = np.random.default_rng(111)
    for i in range(9):
        f = rng.integers(540, 1260) / 12.0                # a multiple of 1/12 Hz: whole cycles in the loop
        w = rng.integers(2, 9) / 12.0
        ph = rng.uniform(0, TAU)
        voice = np.sin(TAU * f * t + ph) + 0.5 * np.sin(TAU * 2 * f * t + ph) + 0.25 * np.sin(TAU * 3 * f * t)
        hums += voice * (0.7 + 0.3 * np.sin(TAU * w * t + ph)) * rng.uniform(0.4, 1.0)
    clatter = shaped_noise(s, band(300, 1800), 112, sr) * (0.6 + 0.4 * np.sin(TAU * 25 * t) ** 2)
    rumble = shaped_noise(s, lowpass(200), 113, sr)
    return norm(hums * 0.5 + clatter * 0.22 + rumble * 0.4, 0.55)


HIJAZ_D = [146.83, 155.56, 185.0, 196.0, 220.0, 233.08, 261.63, 293.66]   # D Eb F# G A Bb C D


def pad_note(freq, seconds, sr=SR_BED):
    t = t_axis(seconds, sr)
    env = np.sin(np.pi * t / seconds) ** 1.2
    return (np.sin(TAU * freq * t) + 0.5 * np.sin(TAU * freq * 2.003 * t) + 0.3 * np.sin(TAU * freq * 0.5 * t)) * env


def music_calm():
    """16 s loop: a slow drone and pad on D with sparse plucked notes in D Hijaz."""
    s, sr = 16.0, SR_BED
    out = np.zeros(int(s * sr))
    for i, (root, fifth) in enumerate([(73.42, 110.0), (98.0, 146.83), (116.54, 174.61), (73.42, 110.0)]):
        place(out, pad_note(root, 5.0) * 0.5, i * 4.0 - 0.5, sr, wrap=True)
        place(out, pad_note(fifth, 5.0) * 0.3, i * 4.0 - 0.5, sr, wrap=True)
    melody = [(0.0, 4), (1.0, 5), (1.5, 4), (2.0, 2), (4.0, 3), (5.0, 2), (6.0, 1), (7.0, 0), (8.0, 4), (9.0, 6), (9.5, 5), (10.0, 4), (12.0, 2), (13.0, 1), (14.0, 0), (15.0, 2)]
    for k, (at, degree) in enumerate(melody):
        note = pluck(HIJAZ_D[degree] * 2, 1.8, sr, seed=200 + k)
        place(out, note * decay(t_axis(1.8, sr), 0.7) * 0.35, at, sr, wrap=True)
    return norm(filt_loop(out, lowpass(3800), sr), 0.5)


def filt_loop(x, gain, sr):
    spec = np.fft.rfft(x) * gain(np.fft.rfftfreq(len(x), 1 / sr))
    return np.fft.irfft(spec, len(x))


def music_tense():
    """16 s loop at 120 bpm: a low ostinato, darbuka-like dum and tek, a tight pad."""
    s, sr = 16.0, SR_BED
    out = np.zeros(int(s * sr))
    beat = 0.5
    ostinato = [0, 0, 1, 0, 0, 0, 2, 1]
    for i in range(32 * 2):
        degree = ostinato[i % 8]
        note = pluck(HIJAZ_D[degree] / 2, 0.3, sr, seed=300 + i % 8, damp=0.99)
        place(out, note * decay(t_axis(0.3, sr), 0.12) * 0.5, i * beat / 2, sr, wrap=True)
    dum_t = t_axis(0.3, sr)
    dum = np.sin(TAU * np.cumsum(95 - 40 * dum_t / 0.3) / sr) * decay(dum_t, 0.09)
    tek_t = t_axis(0.08, sr)
    tek = filt(np.random.default_rng(310).standard_normal(len(tek_t)), band(1500, 6000), sr) * decay(tek_t, 0.015)
    pattern = "D..T..T.D.D.T..."                              # maqsum-ish, one bar of 16 sixteenths
    for bar in range(8):
        for i, c in enumerate(pattern):
            at = bar * 2.0 + i * 0.125
            if c == "D":
                place(out, dum * 0.9, at, sr, wrap=True)
            elif c == "T":
                place(out, tek * 0.5, at, sr, wrap=True)
    for i, f in enumerate([146.83, 155.56, 146.83, 185.0]):
        place(out, pad_note(f, 4.6) * 0.22, i * 4.0 - 0.3, sr, wrap=True)
    return norm(filt_loop(out, lowpass(5000), sr), 0.55)


# ---------- neighbor mumbles (placeholders for the real voice lines) ----------

MOODS = {
    # base pitch, pitch move over the line, syllables per second, loudness, seconds
    "grumble": (105.0, -0.25, 4.5, 0.55, 1.2),
    "shout": (210.0, 0.25, 5.5, 0.85, 1.0),
    "thanks": (175.0, 0.10, 4.0, 0.6, 0.9),
    "payup": (140.0, -0.05, 5.0, 0.6, 1.1),
}


def mumble(mood, seed):
    base, move, rate, loud, s = MOODS[mood]
    rng = np.random.default_rng(seed)
    t = t_axis(s)
    contour = base * (1 + move * t / s) * (1 + 0.06 * np.sin(TAU * rng.uniform(2, 4) * t + rng.uniform(0, 6)))
    ph = TAU * np.cumsum(contour) / SR
    glottal = sum(np.sin(k * ph) / k for k in range(1, 24))
    f1, f2 = rng.uniform(450, 750), rng.uniform(1100, 1700)
    voiced = filt(glottal, lambda f: 0.15 + np.exp(-((f - f1) / 160) ** 2) + 0.7 * np.exp(-((f - f2) / 240) ** 2))
    syll = np.maximum(0, np.sin(TAU * rate * t + rng.uniform(0, 3))) ** 0.7
    syll *= (rng.uniform(0.5, 1.0, int(s * rate) + 2))[np.minimum((t * rate).astype(int), int(s * rate) + 1)]
    return fade(norm(voiced * syll, loud), a=0.02, r=0.08)


# ---------- the list ----------

def build():
    """name -> (folder, samples, sample rate, is a loop)."""
    files = {}

    def add(folder, name, samples, sr=SR, loop=False):
        files[name] = (folder, samples, sr, loop)

    sfx = "SFX/Synth"
    add(sfx, "gen_loop", gen_loop(), loop=True)
    add(sfx, "gen_rattle_loop", gen_rattle_loop(), loop=True)
    add(sfx, "gen_start", gen_start())
    add(sfx, "gen_pull_01", gen_pull(1))
    add(sfx, "gen_pull_02", gen_pull(2))
    for i in range(3):
        add(sfx, f"gen_sputter_0{i + 1}", gen_sputter(10 + i))
    add(sfx, "gen_stop", gen_stop())
    add(sfx, "gen_overheat", gen_overheat())
    add(sfx, "fuel_pour_loop", fuel_pour_loop(), loop=True)
    add(sfx, "splash", splash())
    add(sfx, "fire_ignite", fire_ignite())
    add(sfx, "fire_loop", fire_loop(), loop=True)
    add(sfx, "extinguisher_loop", extinguisher_loop(), loop=True)
    add(sfx, "belt_squeal_01", belt_squeal(71))
    add(sfx, "belt_squeal_02", belt_squeal(73, 0.7))
    add(sfx, "belt_squeal_loop", belt_squeal_loop(), loop=True)
    add(sfx, "breaker_click_01", breaker_click(74))
    add(sfx, "breaker_click_02", breaker_click(76))
    add(sfx, "breaker_buzz_loop", breaker_buzz_loop(), loop=True)
    add(sfx, "breaker_bang", breaker_bang())
    for i in range(3):
        add(sfx, f"spark_0{i + 1}", spark(77 + i))
    add(sfx, "fixed_ding", fixed_ding())
    add(sfx, "cable_sizzle_01", cable_sizzle(80))
    add(sfx, "cable_sizzle_02", cable_sizzle(82))
    add(sfx, "cable_snap_01", cable_snap(85))
    add(sfx, "cable_snap_02", cable_snap(86))
    add(sfx, "cable_creak_01", cable_creak(87))
    add(sfx, "cable_creak_02", cable_creak(89))
    add(sfx, "cable_pop", cable_pop())
    add(sfx, "plug_in", plug_click(90, 420))
    add(sfx, "plug_out", plug_click(92, 300))
    add(sfx, "pop_out", pop_out())
    add(sfx, "power_on", power_on())
    add(sfx, "power_lost", power_lost())
    add(sfx, "payment_01", payment(93))
    add(sfx, "payment_02", payment(94))
    add(sfx, "upgrade_bought", upgrade_bought())
    add(sfx, "countdown_beep", beep(880.0, 0.16))
    add(sfx, "countdown_go", beep(1318.5, 0.42))
    add(sfx, "shift_start_stinger", shift_start_stinger())
    add(sfx, "shift_end_stinger", shift_end_stinger())
    add(sfx, "summary_good", summary_good())
    add(sfx, "summary_bad", summary_bad())
    add(sfx, "event_stinger", event_stinger())
    add(sfx, "ui_hover", ui_tick(1250, 1150, 0.05))
    add(sfx, "ui_click", ui_tick(760, 520, 0.08))
    add(sfx, "ui_back", ui_tick(520, 340, 0.1))
    add(sfx, "moment_blip", moment_blip())
    add("Ambience", "amb_street", amb_street(), SR_BED, True)
    add("Ambience", "amb_blackout", amb_blackout(), SR_BED, True)
    add("Music", "music_calm", music_calm(), SR_BED, True)
    add("Music", "music_tense", music_tense(), SR_BED, True)
    for mood in MOODS:
        for i in range(3):
            add("Voice/Placeholder", f"{mood}_mumble_0{i + 1}", mumble(mood, 400 + 10 * list(MOODS).index(mood) + i))
    return files


def write_wav(path, samples, sr):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    pcm = np.clip(samples, -1, 1)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes((pcm * 32767).astype("<i2").tobytes())


def check(files):
    """The smallest check that fails when the synthesis breaks: sane levels everywhere, and loops that meet themselves."""
    for name, (_, x, sr, loop) in files.items():
        peak, rms = float(np.max(np.abs(x))), float(np.sqrt(np.mean(x ** 2)))
        assert np.all(np.isfinite(x)), f"{name}: not finite"
        assert 0.05 < peak <= 1.0, f"{name}: peak {peak:.3f}"
        assert rms > 0.005, f"{name}: silent (rms {rms:.4f})"
        if loop:
            # the jump across the loop point must not stand out from the steps inside the clip
            seam = abs(float(x[0] - x[-1]))
            typical = float(np.percentile(np.abs(np.diff(x)), 99.9))
            assert seam <= typical * 1.5 + 1e-4, f"{name}: loop seam {seam:.4f} against {typical:.4f}"
        else:
            assert abs(float(x[0])) < 0.02 and abs(float(x[-1])) < 0.02, f"{name}: starts or ends on a click"
    print(f"check ok: {len(files)} clips")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Audio"))
    ap.add_argument("--check", action="store_true")
    args = ap.parse_args()
    files = build()
    check(files)
    if args.check:
        return
    total = 0
    for name, (folder, samples, sr, loop) in files.items():
        path = os.path.join(args.out, folder, name + ".wav")
        write_wav(path, samples, sr)
        total += os.path.getsize(path)
    print(f"wrote {len(files)} clips, {total / 1e6:.1f} MB, into {os.path.abspath(args.out)}")


if __name__ == "__main__":
    main()
