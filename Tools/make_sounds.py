"""Makes every sound effect and the music of Road Sway (all synthesised, nothing downloaded).

Usage:  python Tools/make_sounds.py [out-folder]
        python Tools/make_sounds.py --crash-only [out-folder]   (only Crash.wav)
Needs numpy.

The sound matches the cartoon look: bouncy, bright and soft-edged (no harsh noise), like the
gold-and-dark buttons. Writes 32 kHz 16-bit WAV files into Car Game/Assets/RoadSway/
Resources/Sounds (or the given folder):

  LaneChange.wav   a soft rising "whoop" with a little air (every lane change)
  LaneBlocked.wav  a short wooden "bonk" (a tilt that cannot be taken)
  Crash.wav        a heavy car crash: deep impact, crunching metal, a dull body thunk, a short
                   glass crunch, gritty scraping and debris rumble, and a last settling thud
                   (nothing that rings or twinkles)
  Tap.wav          the button click of the menus
  Record.wav       a short rising fanfare for a new best distance
  Music.wav        a seamless 60 s upbeat loop (128 BPM, stereo)
"""
import math
import os
import sys
import wave

import numpy as np

RATE = 32000
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Car Game", "Assets", "RoadSway", "Resources", "Sounds")
rng = np.random.default_rng(7)


# ---------------------------------------------------------------- building blocks

def t_axis(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def env(n, attack, release, hold=0.0):
    """Attack/hold/exponential release envelope over n samples (times in seconds)."""
    t = np.arange(n) / RATE
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    r = np.where(t < attack + hold, 1.0, np.exp(-(t - attack - hold) / max(release, 1e-4)))
    return a * r


def sweep(f0, f1, seconds, curve=1.0):
    """Phase of a sine gliding from f0 to f1."""
    t = t_axis(seconds)
    k = (t / seconds) ** curve
    f = f0 + (f1 - f0) * k
    return 2 * np.pi * np.cumsum(f) / RATE


def lowpass(x, cutoff):
    """One-pole low-pass (cutoff may be an array)."""
    a = np.exp(-2 * np.pi * np.broadcast_to(cutoff, x.shape) / RATE)
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc = a[i] * acc + (1 - a[i]) * x[i]
        y[i] = acc
    return y


def lowpass_fast(x, cutoff):
    """Fixed-cutoff one-pole low-pass, as a convolution with its (short) exponential kernel."""
    a = math.exp(-2 * math.pi * cutoff / RATE)
    length = int(math.ceil(10 / (1 - a)))
    kernel = (1 - a) * a ** np.arange(length)
    return np.convolve(x, kernel)[: len(x)]


def highpass_fast(x, cutoff):
    return x - lowpass_fast(x, cutoff)


def noise(seconds):
    return rng.uniform(-1, 1, int(seconds * RATE))


def pad(x, seconds):
    n = int(seconds * RATE)
    return np.pad(x, (0, max(0, n - len(x))))[:n]


def mix(length, *parts):
    """parts: (start seconds, signal)."""
    out = np.zeros(int(length * RATE))
    for start, s in parts:
        i = int(start * RATE)
        j = min(len(out), i + len(s))
        out[i:j] += s[: j - i]
    return out


def finish(x, peak=0.89, fade=0.01):
    x = np.tanh(x * 1.1) / np.tanh(1.1)
    n = int(fade * RATE)
    if n:
        x[-n:] *= np.linspace(1, 0, n)
    m = np.max(np.abs(x))
    return x * (peak / m) if m > 0 else x


def save(name, x, stereo=False):
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(2 if stereo else 1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())
    print(f"{name:16s} {len(x) / RATE / (2 if stereo else 1):5.2f} s")


def note_hz(n):
    """MIDI note number to Hz."""
    return 440 * 2 ** ((n - 69) / 12)


# ---------------------------------------------------------------- sound effects

def lane_change():
    s = 0.16
    tone = np.sin(sweep(520, 880, s, .7)) * env(int(s * RATE), .008, .05)
    tone += .25 * np.sin(2 * sweep(520, 880, s, .7)) * env(int(s * RATE), .008, .03)
    air = lowpass_fast(highpass_fast(noise(s), 900), 4000) * env(int(s * RATE), .03, .05) * .5
    return finish(tone * .7 + air, .55)


def lane_blocked():
    s = 0.2
    n = int(s * RATE)
    body = np.sin(sweep(210, 150, s)) * env(n, .002, .06)
    body += .45 * np.sin(sweep(420 * 1.48, 300 * 1.48, s)) * env(n, .001, .025)
    knock = lowpass_fast(noise(s), 1800) * env(n, .001, .008) * .6
    return finish(body + knock, .6)



def band(x, low, high):
    """Band-pass: high-pass at low, then low-pass at high."""
    return lowpass_fast(highpass_fast(x, low), high)


def crash():
    """A heavy car crash: a deep impact, crunching metal and a gritty slide. Nothing in it rings
    or twinkles (no sine tones above the low thump, no scattered high glass bits), because those
    made the crash sound like collecting a star. It has its own random numbers, so remaking it
    does not change the other sounds."""
    r = np.random.default_rng(11)

    def grit(seconds):
        return r.uniform(-1, 1, int(seconds * RATE))

    s = 1.5
    parts = []
    # 1. The impact: a deep falling thump, a low punch and a short mid-range crack.
    m = int(.45 * RATE)
    thump = np.sin(sweep(92, 30, .45, .5)) * env(m, .002, .16)
    punch = lowpass_fast(grit(.45), 320) * env(m, .001, .06) * 2.4
    crack = band(grit(.45), 300, 2400) * env(m, .0008, .03) * 1.3
    parts.append((0, thump * 1.3 + punch + crack))
    # 2. Crunching metal: dense, low-mid noise grains (body panels folding), dying away.
    for k in range(22):
        start = k * .013 + r.uniform(0, .012)
        length = r.uniform(.03, .08)
        m = int(length * RATE)
        lo = r.uniform(170, 420)
        grain = band(grit(length), lo, lo * r.uniform(3, 4.2)) * env(m, .001, length * .4)
        parts.append((start, grain * (1.3 - k * .045)))
    # 3. A dull body thunk: low band noise, quickly damped (a dented door, not a bell).
    m = int(.3 * RATE)
    thunk = band(grit(.3), 110, 480) * env(m, .001, .07) * 1.6
    parts.append((.018, thunk))
    # 4. Glass: one short, dark crunch inside the hit (no tinkles after it).
    m = int(.12 * RATE)
    glass = band(grit(.12), 1600, 4200) * env(m, .001, .03)
    parts.append((.02, glass * .3))
    # 5. Gritty scraping as the wreck slides and spins: a low, rough rasp, not a whine.
    length = .85
    m = int(length * RATE)
    tt = np.arange(m) / RATE
    cutoff = 900 + 250 * np.sin(2 * np.pi * 3.1 * tt) + 120 * np.sin(2 * np.pi * 1.3 * tt)
    rasp = lowpass_fast(lowpass(highpass_fast(grit(length), 380), cutoff), 1800)
    rasp *= 1 + .25 * np.sin(2 * np.pi * 11 * tt)
    shape = np.clip(tt / .06, 0, 1) * np.clip((length - tt) / .5, 0, 1)
    parts.append((.13, rasp * shape * .34))
    # 6. Rumble of debris under the slide.
    length = .8
    m = int(length * RATE)
    rumble = lowpass_fast(grit(length), 220) * env(m, .02, .28) * 1.2
    parts.append((.08, rumble))
    # 7. The car settling: a last soft thud.
    m = int(.22 * RATE)
    settle = np.sin(sweep(80, 44, .22)) * env(m, .003, .07)
    settle += lowpass_fast(grit(.22), 280) * env(m, .001, .03) * .9
    parts.append((1.0, settle * .6))
    return finish(mix(s, *parts), .92)


def tap():
    s = .09
    n = int(s * RATE)
    click = np.sin(sweep(1250, 820, s, .5)) * env(n, .001, .018)
    click += .3 * lowpass_fast(noise(s), 3000) * env(n, .0005, .004)
    return finish(click, .5)


def record():
    s = 1.25
    parts = []
    notes = (72, 76, 79, 84)
    for k, nn in enumerate(notes):
        start = k * .1
        length = .75 if k == len(notes) - 1 else .3
        m = int(length * RATE)
        tt = np.arange(m) / RATE
        f = note_hz(nn)
        square = np.sign(np.sin(2 * np.pi * f * tt)) * .35 + np.sin(2 * np.pi * f * tt) * .65
        tone = lowpass_fast(square, 3500) * env(m, .005, .18 if k < 3 else .3)
        parts.append((start, tone * .5))
        parts.append((start, np.sin(2 * np.pi * f * 2 * tt) * env(m, .002, .08) * .15))
    # A sparkle on top of the last note.
    for k in range(6):
        m = int(.2 * RATE)
        tt = np.arange(m) / RATE
        parts.append((.3 + k * .06, np.sin(2 * np.pi * note_hz(96 + (k % 3) * 3) * tt) * env(m, .001, .05) * .18))
    return finish(mix(s, *parts), .75)


# ---------------------------------------------------------------- music

BPM = 128
BEAT = 60 / BPM
BARS = 32  # 32 bars at 128 BPM = 60 s
LENGTH = BARS * 4 * BEAT
N = int(round(LENGTH * RATE))


class Track:
    """A circular stereo buffer: notes that ring past the end wrap round to the start, so the
    loop is seamless."""

    def __init__(self):
        self.left = np.zeros(N)
        self.right = np.zeros(N)

    def add(self, beat, signal, gain=1.0, pan=0.0):
        i = int(round(beat * BEAT * RATE)) % N
        idx = (np.arange(len(signal)) + i) % N
        l = gain * math.cos((pan + 1) * math.pi / 4) * math.sqrt(2)
        r = gain * math.sin((pan + 1) * math.pi / 4) * math.sqrt(2)
        np.add.at(self.left, idx, signal * l)
        np.add.at(self.right, idx, signal * r)


def kick():
    m = int(.32 * RATE)
    tt = np.arange(m) / RATE
    f = 52 + 120 * np.exp(-tt / .03)
    body = np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-tt / .11)
    # A short click on top, so the beat is heard on phone speakers too.
    click = lowpass_fast(rng.uniform(-1, 1, m), 4000) * np.exp(-tt / .004) * .5
    return body + click


def snare():
    m = int(.22 * RATE)
    tt = np.arange(m) / RATE
    body = np.sin(2 * np.pi * 190 * tt) * np.exp(-tt / .05) * .5
    hiss = highpass_fast(lowpass_fast(rng.uniform(-1, 1, m), 7000), 1200) * np.exp(-tt / .07)
    return body + hiss * .8


def clap():
    m = int(.2 * RATE)
    tt = np.arange(m) / RATE
    hiss = highpass_fast(lowpass_fast(rng.uniform(-1, 1, m), 5000), 900)
    shape = np.exp(-tt / .06)
    for off in (.008, .016):
        shape += .6 * np.exp(-np.clip(tt - off, 0, None) / .01) * (tt > off)
    return hiss * shape * .7


def hat(open_=False):
    m = int((.2 if open_ else .05) * RATE)
    tt = np.arange(m) / RATE
    return highpass_fast(rng.uniform(-1, 1, m), 7000) * np.exp(-tt / (.07 if open_ else .015))


def bass_note(nn, beats):
    m = int(beats * BEAT * RATE)
    tt = np.arange(m) / RATE
    f = note_hz(nn)
    saw = 2 * ((f * tt) % 1) - 1
    sub = np.sin(2 * np.pi * f * tt)
    # Bright enough (harmonics up to ~1.2 kHz) to be heard on a phone, which has no deep bass.
    tone = lowpass_fast(saw * .8 + sub * .5, 1200)
    return tone * env(m, .004, beats * BEAT * .6, beats * BEAT * .3)


def pad_chord(notes, beats):
    m = int(beats * BEAT * RATE)
    tt = np.arange(m) / RATE
    out = np.zeros(m)
    for nn in notes:
        f = note_hz(nn)
        for detune in (-.12, .12):
            ff = f * 2 ** (detune / 12)
            out += 2 * ((ff * tt) % 1) - 1
    out = lowpass_fast(out / (len(notes) * 2), 1400)
    a = np.clip(tt / .08, 0, 1)
    r = np.clip((beats * BEAT - tt) / .15, 0, 1)
    return out * a * r


def pluck(nn, beats=.5):
    m = int(beats * BEAT * RATE * 1.6)
    tt = np.arange(m) / RATE
    f = note_hz(nn)
    sq = np.sign(np.sin(2 * np.pi * f * tt))
    return lowpass_fast(sq * .5 + np.sin(2 * np.pi * f * tt) * .5, 2600) * np.exp(-tt / .11)


def lead_note(nn, beats):
    m = int(beats * BEAT * RATE)
    tt = np.arange(m) / RATE
    f = note_hz(nn) * (1 + .006 * np.sin(2 * np.pi * 5.5 * tt) * np.clip((tt - .12) / .2, 0, 1))
    phase = 2 * np.pi * np.cumsum(f) / RATE
    # A rounded pulse: bright like a toy synth, softened so it never gets harsh.
    pulse = np.tanh(3 * np.sin(phase)) * .6 + np.sin(2 * phase) * .15
    tone = lowpass_fast(pulse, 3200)
    a = np.clip(tt / .01, 0, 1)
    r = np.clip((beats * BEAT - tt) / .05, 0, 1) * np.exp(-tt / (beats * BEAT * 2.5))
    return tone * a * r


def music():
    drums, bass, pads, arp, lead = Track(), Track(), Track(), Track(), Track()
    # I-V-vi-IV in C major, then IV-V-iii-vi for the second half of each 16 bars.
    prog_a = [(48, (60, 64, 67)), (43, (59, 62, 67)), (45, (60, 64, 69)), (41, (60, 65, 69))]
    prog_b = [(41, (60, 65, 69)), (43, (59, 62, 67)), (40, (59, 64, 67)), (45, (60, 64, 69))]
    K, S, C, H, O = kick(), snare(), clap(), hat(), hat(True)
    # Melody (MIDI note, beats) per 4 bars; beats add up to 16.
    melody_a = [(76, 1), (79, 1), (76, .5), (74, .5), (72, 1), (74, 1.5), (71, .5), (67, 2),
                (72, 1), (76, 1), (79, 1.5), (81, .5), (77, 2), (76, 2)]
    melody_b = [(77, 1), (76, .5), (74, .5), (72, 1), (74, 1), (79, 1.5), (77, .5), (76, 2),
                (76, .5), (77, .5), (79, 1), (83, 1), (84, 1.5), (83, .5), (79, 1), (76, 2)]
    for bar in range(BARS):
        section = bar // 8  # 0 intro groove, 1 melody, 2 melody b, 3 lift + fill
        prog = prog_a if (bar // 4) % 2 == 0 else prog_b
        root, chord = prog[bar % 4]
        b0 = bar * 4
        # Drums: four-on-the-floor kick, clap on 2 and 4, bouncy off-beat hats.
        for beat in range(4):
            drums.add(b0 + beat, K, .6)
            drums.add(b0 + beat + .5, O if beat == 3 else H, .22 if beat == 3 else .3, .25)
            drums.add(b0 + beat + .25, H, .12, -.25)
            drums.add(b0 + beat + .75, H, .14, -.25)
        drums.add(b0 + 1, S, .45)
        drums.add(b0 + 3, S, .45)
        drums.add(b0 + 1, C, .35, .1)
        drums.add(b0 + 3, C, .35, -.1)
        if bar % 8 == 7:  # a fill into the next section
            for k, at in enumerate((3, 3.25, 3.5, 3.75)):
                drums.add(b0 + at, S, .25 + k * .08, (k - 1.5) * .2)
        # Bass: root on the beat, octave bounce on the off-beats.
        for e in range(8):
            nn = root - 12 if e % 2 == 0 else root
            bass.add(b0 + e * .5, bass_note(nn, .45), .32)
        # Pads, from the second section on (softer in the intro).
        pads.add(b0, pad_chord(chord, 4), .26 if section == 0 else .36, 0)
        # Arpeggio plucks in sixteenths across the chord.
        notes = [chord[0], chord[1], chord[2], chord[1] + 12, chord[2], chord[1]] * 3
        for k in range(16):
            if section == 0 and k % 2:
                continue
            arp.add(b0 + k * .25, pluck(notes[k] + 12), .2, .45 if k % 2 else -.45)
    # The lead melody over sections 1-3.
    for block in range(2, 8):
        melody = melody_a if block % 2 == 0 else melody_b
        beat = block * 16
        for nn, length in melody:
            lead.add(beat, lead_note(nn, length * .95), .5, .1)
            beat += length
    # A simple stereo echo on the lead and arp: 3/8 of a bar.
    delay = int(round(1.5 * BEAT * RATE))
    for tr, fb in ((lead, .28), (arp, .22)):
        l, r = tr.left.copy(), tr.right.copy()
        tr.left += np.roll(r, delay) * fb
        tr.right += np.roll(l, delay) * fb
    # Sidechain-style pump: everything but the drums ducks a little on each kick.
    t = (np.arange(N) / RATE) % BEAT
    pump = 1 - .35 * np.exp(-t / .09)
    left = drums.left + (bass.left + pads.left + arp.left + lead.left) * pump
    right = drums.right + (bass.right + pads.right + arp.right + lead.right) * pump
    # Nothing below ~40 Hz: phones cannot play it, and it only eats loudness.
    left, right = highpass_fast(left, 40), highpass_fast(right, 40)
    m = max(np.max(np.abs(left)), np.max(np.abs(right)))
    left, right = left / m, right / m
    left = np.tanh(left * 1.4) / np.tanh(1.4) * .9
    right = np.tanh(right * 1.4) / np.tanh(1.4) * .9
    stereo = np.empty(N * 2)
    stereo[0::2] = left
    stereo[1::2] = right
    return stereo


def main():
    global OUT
    args = sys.argv[1:]
    if args[:1] == ["--crash-only"]:
        # Remakes only Crash.wav (it has its own random numbers), leaving the rest untouched.
        if len(args) > 1:
            OUT = args[1]
        os.makedirs(OUT, exist_ok=True)
        save("Crash.wav", crash())
        return
    if args:
        OUT = args[0]
    os.makedirs(OUT, exist_ok=True)
    save("LaneChange.wav", lane_change())
    save("LaneBlocked.wav", lane_blocked())
    save("Crash.wav", crash())
    save("Tap.wav", tap())
    save("Record.wav", record())
    save("Music.wav", music(), stereo=True)


if __name__ == "__main__":
    main()
