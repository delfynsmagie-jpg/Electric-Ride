#!/usr/bin/env python3
"""
Electric Ride radio: composes and renders the in-game music (original tracks, written
by this script, no samples). Four stations, two tracks each:

  electro  - synthwave / electro (arpeggios, big pads, gated snare, side-chained bass)
  chill    - chill / lo-fi (jazzy electric piano, soft swung drums, vinyl crackle, tape wobble)
  hiphop   - hip-hop instrumental (boom bap drums, 808 sub bass, piano and bell motifs)
  rock     - energetic rock (distorted power chords, bass, live drums, lead guitar)

Usage: python3 tools/make_music.py [out_dir] [track ...]
Writes <out_dir>/<station>_<n>.ogg (default Assets/Resources/ElectricRide/Music).
Needs numpy, scipy and ffmpeg (libvorbis).
"""
import math
import os
import subprocess
import sys

import numpy as np
from scipy import signal

SR = 44100
RNG_SEEDS = {}


def hz(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


# ----------------------------------------------------------------------------- oscillators

def _blep(p, dt):
    out = np.zeros_like(p)
    a = p < dt
    x = p[a] / dt[a] if np.ndim(dt) else p[a] / dt
    out[a] = x + x - x * x - 1.0
    b = p > 1.0 - (dt if not np.ndim(dt) else dt)
    if np.ndim(dt):
        x = (p[b] - 1.0) / dt[b]
    else:
        x = (p[b] - 1.0) / dt
    out[b] = x * x + x + x + 1.0
    return out


def phase_of(freq, n):
    """Phase (0..1) for a constant or per-sample frequency."""
    if np.ndim(freq):
        return np.cumsum(freq / SR) % 1.0
    return (np.arange(n) * freq / SR) % 1.0


def saw(freq, n, offset=0.0):
    p = (phase_of(freq, n) + offset) % 1.0
    dt = (freq / SR) if not np.ndim(freq) else freq / SR
    return 2.0 * p - 1.0 - _blep(p, dt)


def square(freq, n, width=0.5):
    return 0.5 * (saw(freq, n) - saw(freq, n, width))


def sine(freq, n, phase=0.0):
    if np.ndim(freq):
        return np.sin(2 * np.pi * np.cumsum(freq / SR) + phase)
    return np.sin(2 * np.pi * freq * np.arange(n) / SR + phase)


def tri(freq, n):
    p = phase_of(freq, n)
    return 4.0 * np.abs(p - 0.5) - 1.0


def noise(n, rng):
    return rng.uniform(-1.0, 1.0, n)


# ----------------------------------------------------------------------------- filters

def lowpass(x, cutoff, q=0.707):
    b, a = rbj("low", cutoff, q)
    return signal.lfilter(b, a, x)


def highpass(x, cutoff, q=0.707):
    b, a = rbj("high", cutoff, q)
    return signal.lfilter(b, a, x)


def bandpass(x, cutoff, q=1.0):
    b, a = rbj("band", cutoff, q)
    return signal.lfilter(b, a, x)


def peak(x, cutoff, gain_db, q=1.0):
    b, a = rbj("peak", cutoff, q, gain_db)
    return signal.lfilter(b, a, x)


def rbj(kind, f, q, gain_db=0.0):
    f = min(max(f, 10.0), SR * 0.45)
    w = 2 * math.pi * f / SR
    cw, sw = math.cos(w), math.sin(w)
    al = sw / (2 * q)
    if kind == "low":
        b = [(1 - cw) / 2, 1 - cw, (1 - cw) / 2]
        a = [1 + al, -2 * cw, 1 - al]
    elif kind == "high":
        b = [(1 + cw) / 2, -(1 + cw), (1 + cw) / 2]
        a = [1 + al, -2 * cw, 1 - al]
    elif kind == "band":
        b = [al, 0, -al]
        a = [1 + al, -2 * cw, 1 - al]
    else:
        A = 10 ** (gain_db / 40)
        b = [1 + al * A, -2 * cw, 1 - al * A]
        a = [1 + al / A, -2 * cw, 1 - al / A]
    return np.array(b) / a[0], np.array(a) / a[0]


def sweep_lowpass(x, cutoffs, q=0.9, block=128):
    """Low-pass whose cutoff follows a per-sample curve (filter envelopes)."""
    y = np.zeros_like(x)
    zi = np.zeros(2)
    for s in range(0, len(x), block):
        b, a = rbj("low", float(cutoffs[min(s, len(cutoffs) - 1)]), q)
        seg, zi = signal.lfilter(b, a, x[s:s + block], zi=zi)
        y[s:s + block] = seg
    return y


# ----------------------------------------------------------------------------- envelopes

def adsr(n, a, d, s, r, hold):
    """Attack, decay, sustain level, release (seconds); the note is held for `hold` s."""
    t = np.arange(n) / SR
    env = np.where(t < a, t / max(a, 1e-4), s + (1 - s) * np.exp(-(t - a) / max(d, 1e-4)))
    rel = t > hold
    if np.any(rel):
        at_hold = env[min(int(hold * SR), n - 1)]
        env[rel] = at_hold * np.exp(-(t[rel] - hold) / max(r, 1e-4))
    return env


def decay(n, tau):
    return np.exp(-np.arange(n) / SR / tau)


# ----------------------------------------------------------------------------- instruments

def kick(rng, punch=1.0, length=0.45, low=46.0, body=6.5):
    n = int(length * SR)
    t = np.arange(n) / SR
    f = low + 120.0 * punch * np.exp(-t * 32.0)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * body)
    x += 0.35 * punch * noise(n, rng) * np.exp(-t * 260.0)
    return np.tanh(1.6 * x)


def kick808(rng, length=1.1):
    n = int(length * SR)
    t = np.arange(n) / SR
    f = 48.0 + 70.0 * np.exp(-t * 28.0)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 2.6)
    return np.tanh(2.2 * x) * 0.9


def snare(rng, tone=185.0, length=0.32, snap=1.0, tail=14.0):
    n = int(length * SR)
    t = np.arange(n) / SR
    body = (np.sin(2 * np.pi * tone * t) + 0.5 * np.sin(2 * np.pi * tone * 1.78 * t)) * np.exp(-t * 26.0)
    nz = bandpass(noise(n, rng), 3200.0, 0.6) * np.exp(-t * tail) * 1.6 * snap
    nz += highpass(noise(n, rng), 6000.0) * np.exp(-t * 30.0) * 0.5 * snap
    return np.tanh(0.7 * body + nz)


def clap(rng):
    n = int(0.35 * SR)
    t = np.arange(n) / SR
    env = np.zeros(n)
    for k, off in enumerate((0.0, 0.011, 0.022)):
        i = int(off * SR)
        env[i:] += np.exp(-(t[i:] - off) * (180.0 if k < 2 else 16.0))
    return bandpass(noise(n, rng), 1600.0, 0.9) * env * 1.8


def rim(rng):
    n = int(0.08 * SR)
    t = np.arange(n) / SR
    return (np.sin(2 * np.pi * 1750 * t) * 0.6 + bandpass(noise(n, rng), 2500, 2.0)) * np.exp(-t * 90.0)


def hat(rng, open_=False, bright=1.0):
    n = int((0.45 if open_ else 0.09) * SR)
    t = np.arange(n) / SR
    metal = np.zeros(n)
    for r in (2.0, 3.0, 4.16, 5.43, 6.79, 8.21):
        metal += square(r * 287.0, n)
    x = 0.55 * metal + noise(n, rng)
    x = highpass(highpass(x, 7000.0 * bright), 7000.0 * bright)
    return x * np.exp(-t * (7.0 if open_ else 55.0)) * 0.5


def crash(rng, length=2.4):
    n = int(length * SR)
    t = np.arange(n) / SR
    metal = np.zeros(n)
    for r in (1.0, 1.47, 2.13, 2.9, 3.71, 4.2):
        metal += square(r * 340.0, n)
    x = highpass(0.4 * metal + noise(n, rng), 4500.0)
    return x * np.exp(-t * 2.2) * (1 - np.exp(-t * 400)) * 0.45


def tom(rng, f0):
    n = int(0.4 * SR)
    t = np.arange(n) / SR
    f = f0 * (1 + 0.5 * np.exp(-t * 20))
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 9.0) + 0.1 * noise(n, rng) * np.exp(-t * 60)


def epiano(m, dur, vel=1.0, bright=1.0):
    """Electric piano (FM tine): bell attack that softens, with a warm body."""
    f = hz(m)
    n = int((dur + 1.2) * SR)
    t = np.arange(n) / SR
    index = (1.6 * bright * vel + 0.25) * np.exp(-t * 3.2) + 0.15
    mod = np.sin(2 * np.pi * f * t) * index
    car = np.sin(2 * np.pi * f * t + mod)
    tine = np.sin(2 * np.pi * f * 7.0 * t) * np.exp(-t * 14.0) * 0.12 * bright
    body = 0.35 * np.sin(2 * np.pi * f * 0.5 * t) * np.exp(-t * 2.0) * (m > 52)
    env = np.exp(-t * 1.1) * adsr(n, 0.003, 10, 1.0, 0.25, dur)
    return (car + tine + body) * env * vel * 0.5


def pad(m, dur, bright=1.0, voices=3, attack=0.5, release=1.0):
    f = hz(m)
    n = int((dur + release * 3) * SR)
    x = np.zeros(n)
    for k in range(voices):
        det = (k - (voices - 1) / 2) * 0.0055
        x += saw(f * (1 + det), n, offset=k * 0.31)
    x /= voices
    x = lowpass(lowpass(x, 1800.0 * bright, 0.6), 2600.0 * bright, 0.6)
    return x * adsr(n, attack, 1.5, 0.8, release, dur) * 0.6


def pluck(m, dur, bright=1.0, decay_s=0.25):
    f = hz(m)
    n = int((dur + 0.4) * SR)
    t = np.arange(n) / SR
    x = 0.6 * saw(f, n) + 0.4 * square(f * 1.003, n, 0.3)
    cut = 500.0 + 5200.0 * bright * np.exp(-t / decay_s)
    x = sweep_lowpass(x, cut, 1.4)
    return x * adsr(n, 0.002, decay_s * 2.2, 0.25, 0.12, dur) * 0.45


def bass_synth(m, dur, cutoff=700.0, glide_from=None, shape="saw"):
    f = hz(m)
    n = int((dur + 0.12) * SR)
    t = np.arange(n) / SR
    if glide_from is not None:
        freq = f * (hz(glide_from) / f) ** np.exp(-t * 40.0)
    else:
        freq = np.full(n, f)
    x = saw(freq, n) if shape == "saw" else square(freq, n, 0.5)
    x = 0.75 * x + 0.5 * sine(freq * 0.5, n)
    x = sweep_lowpass(x, cutoff * (1 + 2.5 * np.exp(-t * 18.0)), 1.1)
    return np.tanh(1.4 * x) * adsr(n, 0.003, 0.25, 0.75, 0.06, dur) * 0.55


def sub808(m, dur, glide_from=None):
    f = hz(m)
    n = int((dur + 0.25) * SR)
    t = np.arange(n) / SR
    freq = f * (hz(glide_from) / f) ** np.exp(-t * 14.0) if glide_from is not None else np.full(n, f)
    x = sine(freq, n) + 0.12 * sine(freq * 2, n)
    x = np.tanh(1.8 * x) * adsr(n, 0.004, 1.2, 0.55, 0.15, dur)
    return x * 0.7


def upright(m, dur):
    f = hz(m)
    n = int((dur + 0.3) * SR)
    t = np.arange(n) / SR
    x = sine(f, n) + 0.35 * tri(f * 2, n) * np.exp(-t * 6) + 0.15 * sine(f * 3, n) * np.exp(-t * 10)
    return x * adsr(n, 0.006, 0.5, 0.35, 0.1, dur) * 0.55


def lead(m, dur, bright=1.0, vibrato=True, prev=None):
    f = hz(m)
    n = int((dur + 0.3) * SR)
    t = np.arange(n) / SR
    freq = np.full(n, f)
    if prev is not None:
        freq = f * (hz(prev) / f) ** np.exp(-t * 35.0)
    if vibrato:
        freq = freq * (1 + 0.006 * np.sin(2 * np.pi * 5.5 * t) * np.clip((t - 0.18) * 4, 0, 1))
    x = 0.6 * saw(freq, n) + 0.4 * square(freq * 1.004, n)
    x = lowpass(x, 2600.0 * bright, 1.0)
    return x * adsr(n, 0.01, 0.4, 0.7, 0.18, dur) * 0.35


def bell(m, dur):
    f = hz(m)
    n = int((dur + 1.5) * SR)
    t = np.arange(n) / SR
    mod = np.sin(2 * np.pi * f * 3.5 * t) * 2.0 * np.exp(-t * 4.0)
    return np.sin(2 * np.pi * f * t + mod) * np.exp(-t * 2.2) * 0.3


def karplus(m, dur, rng, damp=0.996, bright=0.5):
    """Plucked string (Karplus-Strong), computed one period at a time."""
    f = hz(m)
    N = max(2, int(round(SR / f)))
    n = int((dur + 0.05) * SR)
    y = np.zeros(n + N + 1)
    exc = noise(N, rng)
    exc = lowpass(exc, 1500 + 7000 * bright)
    y[:N] = exc
    i = N
    while i < n + N:
        j = min(i + N, n + N)
        a = y[i - N:j - N]
        b = y[i - N - 1:j - N - 1] if i - N - 1 >= 0 else np.concatenate(([0.0], y[i - N:j - N - 1]))
        y[i:j] = damp * 0.5 * (a + b)
        i = j
    return y[N:N + n]


def guitar_chord(root, dur, rng, mute=False, strum=0.008, fifth=True):
    notes = [root, root + 7, root + 12] if fifth else [root]
    n = int((dur + 0.05) * SR)
    x = np.zeros(n)
    for k, m in enumerate(notes):
        s = karplus(m, dur, rng, damp=0.985 if mute else 0.9975, bright=0.3 if mute else 0.7)
        off = int(k * strum * SR)
        x[off:] += s[:n - off]
    t = np.arange(n) / SR
    if mute:
        x *= np.exp(-t * 14.0)
    x *= adsr(n, 0.001, 10, 1.0, 0.03, dur)
    return x


def distort(x, gain=9.0, tone=4200.0):
    y = np.tanh(gain * highpass(x, 110.0))
    y = lowpass(lowpass(y, tone, 0.8), tone * 1.2, 0.7)   # cabinet
    y = peak(y, 1800.0, 3.0, 0.8)
    y = peak(y, 400.0, -2.5, 1.0)
    return y * 0.5


# ----------------------------------------------------------------------------- mixing

class Mix:
    def __init__(self, seconds):
        self.n = int(seconds * SR) + SR * 4
        self.bus = {}

    def add(self, bus, start, x, gain=1.0, pan=0.0):
        if bus not in self.bus:
            self.bus[bus] = np.zeros((2, self.n))
        i = int(start * SR)
        if i >= self.n:
            return
        x = x[: self.n - i] * gain
        l = math.cos((pan + 1) * math.pi / 4) * math.sqrt(2)
        r = math.sin((pan + 1) * math.pi / 4) * math.sqrt(2)
        self.bus[bus][0, i:i + len(x)] += x * l
        self.bus[bus][1, i:i + len(x)] += x * r

    def get(self, bus):
        return self.bus.get(bus, np.zeros((2, self.n)))


def reverb_ir(seconds, rng, dark=6000.0):
    n = int(seconds * SR)
    t = np.arange(n) / SR
    ir = []
    for ch in range(2):
        x = noise(n, rng) * np.exp(-t * 6.9 / seconds)
        x = lowpass(x, dark)
        x[: int(0.012 * SR)] *= np.linspace(0, 1, int(0.012 * SR))
        ir.append(x / np.sqrt(np.sum(x * x)))
    return ir


def reverb(st, seconds, rng, wet=0.25, dark=6000.0, predelay=0.02):
    ir = reverb_ir(seconds, rng, dark)
    out = np.zeros_like(st)
    mono = st.mean(axis=0)
    pd = int(predelay * SR)
    for ch in range(2):
        r = signal.oaconvolve(mono, ir[ch])[: st.shape[1]]
        out[ch, pd:] = r[: st.shape[1] - pd]
    return st + out * wet


def delay(st, seconds, feedback=0.35, wet=0.25, cutoff=3500.0):
    d = int(seconds * SR)
    out = np.zeros_like(st)
    for ch in range(2):
        x = st[1 - ch] if ch == 1 else st[ch]      # ping-pong
        y = np.zeros_like(x)
        y[d:] = x[:-d]
        acc = y.copy()
        tap = y
        for _ in range(5):
            tap = np.concatenate((np.zeros(d), tap[:-d])) * feedback
            acc += tap
        out[ch] = lowpass(acc, cutoff)
    return st + out * wet


def sidechain(st, kick_times, depth=0.6, release=0.16):
    n = st.shape[1]
    g = np.ones(n)
    tau = np.arange(int(release * SR * 4)) / SR
    shape = 1.0 - depth * np.exp(-tau / release)
    for kt in kick_times:
        i = int(kt * SR)
        if i >= n:
            continue
        j = min(n, i + len(shape))
        g[i:j] = np.minimum(g[i:j], shape[: j - i])
    return st * g


def master(st, target_rms=0.16):
    st = np.vstack([highpass(st[0], 28.0), highpass(st[1], 28.0)])
    # slow compressor (RMS follower) then soft clip
    env = np.sqrt(lowpass(np.mean(st ** 2, axis=0), 3.0, 0.5).clip(1e-9))
    rms = np.sqrt(np.mean(st ** 2)) + 1e-9
    thr = rms * 1.4
    gain = np.where(env > thr, (thr / env) ** 0.5, 1.0)
    st = st * gain
    st *= target_rms / (np.sqrt(np.mean(st ** 2)) + 1e-9)
    st = np.tanh(st * 1.15) / np.tanh(1.15)
    pk = np.max(np.abs(st))
    if pk > 0.95:
        st *= 0.95 / pk
    return st


def fade(st, fade_in, fade_out, length):
    n = int(length * SR)
    st = st[:, :n]
    a = int(fade_in * SR)
    b = int(fade_out * SR)
    if a:
        st[:, :a] *= np.linspace(0, 1, a) ** 2
    if b:
        st[:, -b:] *= np.linspace(1, 0, b) ** 1.5
    return st


# ----------------------------------------------------------------------------- harmony

SCALES = {"minor": [0, 2, 3, 5, 7, 8, 10], "major": [0, 2, 4, 5, 7, 9, 11], "dorian": [0, 2, 3, 5, 7, 9, 10],
          "minpent": [0, 3, 5, 7, 10]}


def scale_notes(key, scale, lo=36, hi=96):
    return [m for m in range(lo, hi) if (m - key) % 12 in SCALES[scale]]


def nearest(target, pool):
    return min(pool, key=lambda m: (abs(m - target), m))


def voice(chord, center):
    """Chord (list of pitch classes over a root) voiced close around `center`."""
    out = []
    for pc in chord:
        m = center - 6 + ((pc - (center - 6)) % 12)
        out.append(m)
    return sorted(out)


def melody(rng, chords, key, scale, bars, beats, center, rhythm_bank, density=1.0):
    """
    A phrase made from a two-bar motif: rhythm from the bank, pitches lean on the chord
    tones on strong beats and walk through the scale in between; bar 3 echoes bar 1 on the
    new chord, bar 4 lands on a long chord tone.
    """
    pool = scale_notes(key, scale, center - 12, center + 13)
    motif_r = [rhythm_bank[rng.integers(len(rhythm_bank))] for _ in range(2)]
    contour = rng.integers(-2, 3, size=16)
    notes = []
    prev = center
    for b in range(bars):
        ch = chords[b % len(chords)]
        tones = [m for m in pool if (m % 12) in [(c % 12) for c in ch]]
        if b % 4 == 3:
            # cadence: one long note on a chord tone
            m = nearest(prev, tones)
            notes.append((b * beats, beats * 0.75, m))
            prev = m
            continue
        rhythm = motif_r[b % 2]
        for k, (pos, dur) in enumerate(rhythm):
            if rng.random() > density and k > 0:
                continue
            if pos == 0 or pos % 2 == 0:
                m = nearest(prev + int(contour[k % 16]) * 2, tones)
            else:
                idx = pool.index(nearest(prev, pool))
                step = int(np.sign(contour[(k + b) % 16]) or 1)
                m = pool[max(0, min(len(pool) - 1, idx + step))]
            notes.append((b * beats + pos, dur, m))
            prev = m
    return notes


# ----------------------------------------------------------------------------- styles

def chord_pcs(root, kind):
    table = {"m": [0, 3, 7], "M": [0, 4, 7], "m7": [0, 3, 7, 10], "M7": [0, 4, 7, 11], "7": [0, 4, 7, 10],
             "m9": [0, 3, 7, 10, 14], "M9": [0, 4, 7, 11, 14], "13": [0, 4, 10, 14, 21], "5": [0, 7]}
    return [root + x for x in table[kind]]


def song_form(sections):
    """[(name, bars)] -> list of (bar_index, section_name)."""
    out = []
    b = 0
    for name, bars in sections:
        for k in range(bars):
            out.append((b, name, k))
            b += 1
    return out


def electro(seed, key=57, bpm=112, prog=((0, "m"), (8, "M"), (3, "M"), (10, "M"))):
    rng = np.random.default_rng(seed)
    beat = 60.0 / bpm
    form = song_form([("intro", 8), ("verse", 8), ("chorus", 8), ("break", 4), ("verse", 4), ("chorus", 8), ("outro", 4)])
    bars = len(form)
    length = bars * 4 * beat
    mix = Mix(length)
    chords = [chord_pcs(key + r, k) for r, k in prog]
    kicks = []
    rb = [[(0, 0.5), (0.5, 0.5), (1.5, 0.5), (2, 1.0), (3, 0.5), (3.5, 0.5)],
          [(0, 1.0), (1, 0.5), (1.5, 0.5), (2.5, 0.5), (3, 1.0)],
          [(0, 0.75), (0.75, 0.75), (1.5, 0.5), (2, 0.5), (2.5, 1.5)]]
    mel = melody(rng, chords, key, "minor", 8, 4, key + 24, rb)
    snare_hits = []
    for b, sec, k in form:
        t0 = b * 4 * beat
        ch = chords[b % 4]
        root = ch[0]
        # pad: the whole song except the first bars of the intro
        if sec != "intro" or k >= 2:
            bright = 0.6 if sec in ("intro", "break") else 1.0
            for m in voice(ch, key + 12):
                mix.add("pad", t0, pad(m, 4 * beat - 0.05, bright), 0.22, pan=0.0)
        # arpeggio: 16ths over the chord, filter opening along the intro
        if sec != "outro":
            arp = voice(ch, key + 19) + [voice(ch, key + 19)[0] + 12]
            pattern = [0, 1, 2, 3, 2, 1, 2, 3]
            for s in range(16):
                m = arp[pattern[s % 8]]
                br = (0.25 + 0.75 * (k + s / 16) / 8) if sec == "intro" else 0.8
                mix.add("arp", t0 + s * beat / 4, pluck(m, beat / 4 * 0.9, br, 0.12), 0.16, pan=0.35 if s % 2 else -0.35)
        if sec in ("verse", "chorus", "break") or (sec == "intro" and k >= 4):
            # bass: driving 8ths, octave on the off-beats
            if sec != "break":
                for e in range(8):
                    m = root - 24 + (12 if e % 2 else 0)
                    mix.add("bass", t0 + e * beat / 2, bass_synth(m, beat / 2 * 0.85, 650.0), 0.5)
        if sec in ("verse", "chorus") or (sec == "intro" and k >= 4):
            for q in range(4):
                kt = t0 + q * beat
                mix.add("drums", kt, kick(rng, 1.0), 0.85)
                kicks.append(kt)
                if q in (1, 3) and not (sec == "intro"):
                    mix.add("snare", kt, snare(rng, 200.0, 0.4, 1.1), 0.5)
                    snare_hits.append(kt)
            for e in range(8 if sec != "chorus" else 16):
                step = beat / 2 if sec != "chorus" else beat / 4
                mix.add("drums", t0 + e * step, hat(rng, open_=(sec == "chorus" and e % 4 == 2)), 0.22 if e % 2 else 0.3,
                        pan=0.25)
            if k == 7:
                for s in range(8):
                    mix.add("snare", t0 + 3 * beat + s * beat / 8, snare(rng, 210.0, 0.2, 0.8), 0.18 + 0.04 * s)
        if sec == "chorus":
            prev = None
            for pos, dur, m in mel:
                if (pos // 4) == k:
                    st = t0 + (pos - k * 4) * beat
                    mix.add("lead", st, lead(m, dur * beat * 0.95, 1.0, True, prev), 0.38)
                    prev = m
        if k == 0 and sec in ("chorus", "verse"):
            mix.add("drums", t0, crash(rng), 0.35, pan=-0.2)
    pad_bus = sidechain(mix.get("pad") + mix.get("arp"), kicks, 0.55)
    bass_bus = sidechain(mix.get("bass"), kicks, 0.7, 0.12)
    snare_bus = reverb(mix.get("snare"), 1.6, rng, 0.55, 7000.0)
    lead_bus = delay(mix.get("lead"), beat * 0.75, 0.38, 0.32)
    music = reverb(pad_bus + lead_bus, 2.4, rng, 0.3)
    st = music + bass_bus + snare_bus + mix.get("drums")
    return fade(master(st), 0.0, 4 * beat * 2, length)


def chill(seed, key=53, bpm=80, prog=((2, "m9"), (7, "13"), (0, "M9"), (9, "m9"))):
    rng = np.random.default_rng(seed)
    beat = 60.0 / bpm
    swing = 0.16
    form = song_form([("intro", 4), ("a", 8), ("b", 8), ("a", 8), ("outro", 4)])
    bars = len(form)
    length = bars * 4 * beat
    mix = Mix(length)
    chords = [chord_pcs(key + r, k) for r, k in prog]

    def sw(pos):
        # swung 8ths
        return pos + (swing * beat if (pos / beat) % 1.0 >= 0.49 else 0.0)

    rb = [[(0, 1.5), (1.5, 0.5), (2, 1.0), (3, 1.0)], [(0.5, 1.0), (1.5, 1.5), (3, 1.0)], [(0, 2.0), (2.5, 1.5)]]
    mel = melody(rng, chords, key, "major", 8, 4, key + 24, rb, density=0.8)
    for b, sec, k in form:
        t0 = b * 4 * beat
        ch = chords[b % 4]
        # electric piano comping: a chord on 1 and a push on the "and" of 2
        v = voice(ch, key + 10)
        for hit, ln, vel in ((0.0, 1.4, 0.8), (1.5, 2.2, 0.6)):
            if sec == "intro" and hit > 0:
                continue
            for j, m in enumerate(v):
                mix.add("keys", t0 + sw(hit * beat) + j * 0.012, epiano(m, ln * beat, vel * 0.75, 0.8), 0.3, pan=-0.15 + 0.1 * j)
        if sec != "intro":
            # upright bass: root, then fifth, small walk to the next chord
            nxt = chords[(b + 1) % 4][0]
            line = [(0, ch[0]), (2, ch[0] + 7), (3.5 if b % 2 else 3, nxt - 1 if b % 2 else ch[0] + 12)]
            for pos, m in line:
                mix.add("bass", t0 + sw(pos * beat), upright(m - 24, beat * 1.2), 0.75)
            # soft drums, swung
            for pos in (0, 2.5 if b % 2 else 2.0):
                mix.add("drums", t0 + sw(pos * beat), kick(rng, 0.55, 0.4, 50.0, 8.0), 0.55)
            for pos in (1, 3):
                mix.add("drums", t0 + pos * beat + 0.012, snare(rng, 190.0, 0.28, 0.6, 18.0), 0.3)
                mix.add("drums", t0 + pos * beat, rim(rng), 0.12, pan=0.2)
            for e in range(8):
                mix.add("drums", t0 + sw(e * beat / 2), hat(rng, False, 0.8), 0.13 if e % 2 else 0.18, pan=0.3)
        if sec in ("b",) or (sec == "a" and b > 12):
            for pos, dur, m in mel:
                if (pos // 4) == k:
                    mix.add("mel", t0 + sw((pos - k * 4) * beat), bell(m, dur * beat), 0.32, pan=0.2)
    keys = reverb(mix.get("keys") + mix.get("mel"), 2.0, rng, 0.35, 4000.0)
    st = keys + mix.get("bass") + reverb(mix.get("drums"), 0.9, rng, 0.12, 5000.0)
    # tape: gentle wobble and a darker top
    n = st.shape[1]
    t = np.arange(n) / SR
    wob = 0.0018 * np.sin(2 * np.pi * 0.35 * t) + 0.0007 * np.sin(2 * np.pi * 2.1 * t)
    idx = np.clip(np.arange(n) + wob * SR, 0, n - 1)
    st = np.vstack([np.interp(idx, np.arange(n), st[c]) for c in range(2)])
    st = np.vstack([lowpass(st[c], 5200.0, 0.6) for c in range(2)])
    # vinyl crackle and hiss
    crackle = np.zeros(n)
    pops = rng.integers(0, n, size=int(length * 9))
    crackle[pops] = rng.uniform(-1, 1, size=len(pops)) ** 3
    crackle = highpass(crackle, 1500.0) * 0.5 + lowpass(noise(n, rng), 3000.0) * 0.012
    st = st + np.vstack([crackle, np.roll(crackle, 37)]) * 0.35
    return fade(master(st, 0.13), 1.5, 4 * beat, length)


def hiphop(seed, key=48, bpm=90, prog=((0, "m9"), (5, "m9"), (8, "M7"), (7, "7"))):
    rng = np.random.default_rng(seed)
    beat = 60.0 / bpm
    swing = 0.1
    form = song_form([("intro", 4), ("verse", 8), ("hook", 8), ("verse", 8), ("hook", 8), ("outro", 4)])
    bars = len(form)
    length = bars * 4 * beat
    mix = Mix(length)
    chords = [chord_pcs(key + r, k) for r, k in prog]
    rb = [[(0, 0.5), (0.75, 0.25), (1, 0.5), (2, 0.5), (2.75, 0.75)], [(0.5, 0.5), (1.5, 1.0), (3, 0.5), (3.5, 0.5)]]
    mel = melody(rng, chords, key, "minpent", 8, 4, key + 24, rb, density=0.9)

    def sw(pos):
        return pos + (swing * beat if (pos / (beat / 2)) % 2 >= 0.99 else 0.0)

    for b, sec, k in form:
        t0 = b * 4 * beat
        ch = chords[b % 4]
        v = voice(ch, key + 12)
        # piano chords, short and a bit dusty
        for hit in ((0.0, 0.9), (2.75, 0.6)) if sec != "intro" else ((0.0, 0.9),):
            for j, m in enumerate(v):
                mix.add("keys", t0 + hit[0] * beat + j * 0.008, epiano(m, beat * 1.5, hit[1] * 0.8, 1.2), 0.26, pan=-0.2)
        if sec != "intro":
            # boom bap
            for pos in ((0, 1.75, 2.5) if b % 2 == 0 else (0, 2.5, 3.25)):
                mix.add("drums", t0 + sw(pos * beat), kick(rng, 0.9, 0.5, 48.0, 7.0), 0.9)
            for pos in (1, 3):
                mix.add("drums", t0 + pos * beat, snare(rng, 175.0, 0.35, 1.0, 12.0), 0.55)
                mix.add("drums", t0 + pos * beat + 0.006, clap(rng), 0.3)
            for s in range(16):
                if s % 2 == 1 and rng.random() < 0.35:
                    continue
                vel = 0.2 if s % 4 == 0 else 0.12 if s % 2 == 0 else 0.08
                mix.add("drums", t0 + sw(s * beat / 4), hat(rng, s == 14 and b % 4 == 3), vel, pan=0.3)
            # 808 bass on the kicks, sliding into the next chord
            nxt = chords[(b + 1) % 4][0]
            # kept between C2 and B2 so phone speakers still play it
            lo, lo_next = 36 + ch[0] % 12, 36 + nxt % 12
            mix.add("bass", t0, sub808(lo, beat * 1.6), 0.9)
            mix.add("bass", t0 + 2.5 * beat, sub808(lo, beat * 0.9), 0.75)
            mix.add("bass", t0 + 3.5 * beat, sub808(lo_next, beat * 0.45, glide_from=lo), 0.65)
        if sec == "hook":
            for pos, dur, m in mel:
                if (pos // 4) == k:
                    mix.add("mel", t0 + sw((pos - k * 4) * beat), bell(m + 12, dur * beat), 0.3, pan=0.25)
                    mix.add("mel", t0 + sw((pos - k * 4) * beat), pluck(m, dur * beat * 0.8, 0.6, 0.2), 0.12, pan=-0.25)
    keys = reverb(mix.get("keys"), 1.6, rng, 0.25, 4500.0)
    mel_bus = delay(mix.get("mel"), beat * 0.5, 0.3, 0.25, 3000.0)
    st = keys + reverb(mel_bus, 2.0, rng, 0.25) + mix.get("bass") + mix.get("drums")
    return fade(master(st, 0.16), 0.5, 4 * beat, length)


def rock(seed, key=40, bpm=142, prog=((0, "5"), (8, "5"), (3, "5"), (10, "5"))):
    rng = np.random.default_rng(seed)
    beat = 60.0 / bpm
    form = song_form([("intro", 4), ("verse", 8), ("chorus", 8), ("verse", 8), ("chorus", 8), ("solo", 8), ("chorus", 8), ("end", 2)])
    bars = len(form)
    length = bars * 4 * beat
    mix = Mix(length)
    chords = [chord_pcs(key + r, k) for r, k in prog]
    rb = [[(0, 1.0), (1, 0.5), (1.5, 0.5), (2, 1.5), (3.5, 0.5)], [(0, 0.5), (0.5, 0.5), (1, 1.0), (2, 0.5), (2.5, 0.5), (3, 1.0)]]
    mel = melody(rng, chords, key, "minpent", 8, 4, key + 31, rb)
    solo = melody(np.random.default_rng(seed + 9), chords, key, "minpent", 8, 4, key + 36,
                  [[(0, 0.25), (0.25, 0.25), (0.5, 0.5), (1, 0.25), (1.25, 0.25), (1.5, 0.5), (2, 0.5), (2.5, 0.5), (3, 1.0)]])
    for b, sec, k in form:
        t0 = b * 4 * beat
        root = chords[b % 4][0] + (12 if chords[b % 4][0] < key else 0)
        if sec == "end":
            if k == 0:
                mix.add("gtr", t0, guitar_chord(key, 4 * beat * 2, rng), 0.9, pan=-0.6)
                mix.add("gtr2", t0, guitar_chord(key, 4 * beat * 2, rng), 0.9, pan=0.6)
                mix.add("drums", t0, crash(rng, 3.0), 0.5)
                mix.add("drums", t0, kick(rng, 1.2, 0.5, 50.0, 6.0), 0.9)
                mix.add("bass", t0, bass_synth(key - 12, 4 * beat * 1.8, 900.0, shape="square"), 0.55)
            continue
        mute = sec == "verse"
        # rhythm guitars, doubled left and right
        if sec == "intro" and k < 2:
            for e in range(8):
                mix.add("gtr", t0 + e * beat / 2, guitar_chord(root, beat / 2 * 0.95, rng, True), 0.8, pan=-0.6)
        else:
            for e in range(8):
                for side, bus in ((-0.6, "gtr"), (0.6, "gtr2")):
                    if mute:
                        mix.add(bus, t0 + e * beat / 2 + (0.004 if side > 0 else 0), guitar_chord(root, beat / 2 * 0.95, rng, True), 0.85, pan=side)
                    elif e % 4 == 0:
                        mix.add(bus, t0 + e * beat / 2 + (0.006 if side > 0 else 0), guitar_chord(root, beat * 2 * 0.98, rng, False, 0.012), 0.8, pan=side)
            # bass follows the root
            for e in range(8):
                mix.add("bass", t0 + e * beat / 2, bass_synth(root - 12, beat / 2 * 0.9, 900.0, shape="square"), 0.5)
            # drums
            for e in range(8):
                pos = e * beat / 2
                if e in (0, 4) or (e == 5 and sec != "verse"):
                    mix.add("drums", t0 + pos, kick(rng, 1.2, 0.35, 52.0, 9.0), 0.95)
                if e in (2, 6):
                    mix.add("drums", t0 + pos, snare(rng, 210.0, 0.35, 1.2, 12.0), 0.65)
                cym = crash(rng, 0.6) * 0.5 if sec in ("chorus", "solo") else hat(rng, False, 0.9)
                mix.add("drums", t0 + pos, cym, 0.28 if e % 2 == 0 else 0.2, pan=0.3)
            if k == 0 and sec != "intro":
                mix.add("drums", t0, crash(rng), 0.45, pan=-0.3)
            if k == 7 or (sec == "intro" and k == 3):
                for s, f0 in enumerate((180, 180, 150, 150, 120, 120, 95, 95)):
                    mix.add("drums", t0 + 2 * beat + s * beat / 4, tom(rng, f0), 0.45, pan=-0.4 + s * 0.1)
        if sec in ("chorus", "solo"):
            phrase = mel if sec == "chorus" else solo
            prev = None
            for pos, dur, m in phrase:
                if (pos // 4) == k:
                    st = t0 + (pos - k * 4) * beat
                    x = lead(m, dur * beat, 1.6, True, prev)
                    mix.add("lead", st, x, 0.6)
                    prev = m
    gtr = np.vstack([distort(mix.get("gtr")[0] + mix.get("gtr")[1] * 0, 10.0), np.zeros(mix.n)])
    gtr2 = np.vstack([np.zeros(mix.n), distort(mix.get("gtr2")[1], 10.0)])
    lead_bus = mix.get("lead")
    lead_bus = np.vstack([distort(lead_bus[0] * 0.6, 5.0, 5000.0), distort(lead_bus[1] * 0.6, 5.0, 5000.0)])
    lead_bus = delay(lead_bus, beat * 0.75, 0.3, 0.2)
    bass = np.vstack([np.tanh(1.5 * mix.get("bass")[c]) for c in range(2)])
    st = (gtr + gtr2) * 0.6 + bass * 0.9 + reverb(mix.get("drums"), 1.0, rng, 0.15) + reverb(lead_bus, 1.6, rng, 0.2) * 0.8
    return fade(master(st, 0.17), 0.0, 0.0, length)


TRACKS = {
    "electro_1": lambda: electro(11, key=57, bpm=112),
    "electro_2": lambda: electro(23, key=54, bpm=118, prog=((0, "m"), (5, "m"), (8, "M"), (7, "M"))),
    "chill_1": lambda: chill(31, key=53, bpm=80),
    "chill_2": lambda: chill(47, key=58, bpm=76, prog=((0, "M9"), (9, "m9"), (2, "m9"), (7, "13"))),
    "hiphop_1": lambda: hiphop(53, key=48, bpm=90),
    "hiphop_2": lambda: hiphop(61, key=50, bpm=86, prog=((0, "m9"), (8, "M7"), (3, "M7"), (10, "7"))),
    "rock_1": lambda: rock(71, key=40, bpm=142),
    "rock_2": lambda: rock(89, key=45, bpm=132, prog=((0, "5"), (5, "5"), (7, "5"), (5, "5"))),
}


def write_ogg(st, path, quality=5):
    pcm = (np.clip(st.T, -1, 1) * 32767).astype("<i2").tobytes()
    cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "2", "-i", "-",
           "-c:a", "libvorbis", "-q:a", str(quality), path]
    subprocess.run(cmd, input=pcm, check=True)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "ElectricRide", "Music")
    names = sys.argv[2:] or list(TRACKS)
    os.makedirs(out, exist_ok=True)
    for name in names:
        st = TRACKS[name]()
        path = os.path.join(out, name + ".ogg")
        write_ogg(st, path)
        print(f"{name:10s} {st.shape[1] / SR:6.1f} s  {os.path.getsize(path) / 1024:7.0f} KB")


if __name__ == "__main__":
    main()
