"""Render original game SFX as deterministic 48 kHz mono PCM. Requires NumPy."""
from pathlib import Path
import json
import wave

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "src/AOT_TITAN_GRAPPLE/GameResources/aot/audio"
RATE = 48000

# Duration, variations, peak budget. Keep transient headroom in dense fights.
CUES = {
    "hook": (.34, 3, .66), "reel": (.30, 3, .43), "release": (.21, 2, .50),
    "slash": (.27, 3, .63), "hit": (.23, 3, .62), "nape": (.53, 3, .80),
    "step": (.44, 3, .60), "wall": (2.34, 2, .88), "steam": (2.05, 2, .58),
    "gas": (.34, 3, .48), "titan_swing": (.42, 3, .58),
    "titan_impact": (.46, 3, .76), "heavy_step": (.80, 3, .77),
    "steam_charge": (1.38, 1, .62), "steam_jet": (3.20, 1, .73),
    "warning": (2.48, 1, .66),
    "flare": (.94, 1, .79),
}


class Mix:
    def __init__(self, duration, seed):
        self.rng = np.random.default_rng(seed)
        self.samples = np.zeros(round(duration * RATE))
        self.t = np.arange(self.samples.size) / RATE

    def add(self, signal, start):
        first = round(start * RATE)
        count = min(signal.size, self.samples.size - first)
        if count > 0:
            self.samples[first:first + count] += signal[:count]

    def noise(self, start, length, gain, low, high, attack=.010, decay=4, sweep=0, wobble=0):
        size = max(2, round(length * RATE))
        t = np.arange(size) / RATE
        frequency = np.fft.rfftfreq(size, 1 / RATE)
        spectrum = np.fft.rfft(self.rng.standard_normal(size))
        band = (frequency / (frequency + low)) ** 3 / (1 + (frequency / high) ** 4)
        samples = np.fft.irfft(spectrum * band, size)
        samples /= max(1e-9, samples.std())
        envelope = np.minimum(1, t / attack) * np.exp(-t * decay)
        if sweep:
            air = self.rng.standard_normal(size)
            shade = np.clip(t / length, 0, 1)
            if sweep < 0:
                shade = 1 - shade
            samples += air * shade * abs(sweep)
        if wobble:
            envelope *= .73 + .20 * np.sin(2*np.pi * wobble*t) + .07 * np.sin(2*np.pi * wobble*1.71*t)
        end = np.minimum(1, (length - t) / min(.035, length*.2))
        self.add(gain * samples * envelope * end, start)

    def tone(self, start, length, gain, f0, f1, decay, attack=.005, fm=0):
        t = self.t[:round(length * RATE)]
        phase = 2*np.pi * (f1*t + (f0-f1)*length*(1-np.exp(-6*t/length))/6)
        if fm:
            phase += fm * np.sin(2*np.pi * f0*.29*t)
        envelope = np.minimum(1, t/attack) * np.exp(-t*decay) * np.minimum(1, (length-t)/.02)
        self.add(gain*np.sin(phase)*envelope, start)

    def metal(self, start, gain, base, decay, ratios=(1, 1.61, 2.44, 3.81)):
        self.noise(start, .052, gain*.32, 1000, 6800, .0015, 52)
        for index, ratio in enumerate(ratios):
            frequency = base*ratio*self.rng.uniform(.965, 1.035)
            self.tone(start + index*.001, .26, gain/(1+index*.56), frequency*1.025,
                      frequency, decay + index*8, .0015, .20)

    def thump(self, start, gain, bass, weight):
        self.tone(start, .46, gain*.98, bass*1.8, bass, 8/weight, .009)
        self.tone(start+.007, .27, gain*.57, bass*2.9, bass*1.55, 14/weight, .006)
        self.noise(start, .36, gain*.48, 50, 420, .007, 16/weight)
        self.noise(start+.004, .095, gain*.32, 330, 1800, .003, 29)

    def rubble(self, start, count, duration, gain):
        for _ in range(count):
            offset = self.rng.beta(1.5, 2.5)*duration
            level = gain*self.rng.uniform(.32, 1)*np.exp(-offset*1.6)
            self.noise(start+offset, self.rng.uniform(.043, .17), level,
                       self.rng.uniform(150, 470), self.rng.uniform(1600, 4700), .002, 35)
            stone = self.rng.uniform(120, 480)
            self.tone(start+offset, .09, level*.56, stone*1.15, stone, 33, .003)


def design(cue, mix):
    r = mix.rng
    color = r.uniform(.89, 1.12)
    if cue == "hook":
        mix.metal(0, .34, 1180*color, 36)
        mix.noise(.009, .122, .24, 450, 3500, .006, 19, sweep=-.17)
        mix.tone(.028, .106, .16, 1840*color, 760*color, 18, .011, .8)
        mix.metal(.104+color*.008, .30, 695*color, 31)
        mix.tone(.112, .20, .13, 410*color, 270*color, 12, .007, .8)
    elif cue == "reel":
        mix.noise(0, .29, .22, 350, 3150, .027, 5, wobble=36*color)
        for i in range(7):
            mix.metal(i*.032 + r.uniform(.001, .010), .10*r.uniform(.55, 1), 590*color+i*40, 65)
    elif cue == "release":
        mix.metal(0, .30, 950*color, 42)
        mix.tone(.013, .153, .30, 940*color, 280*color, 18, .003, 1.25)
        mix.noise(.01, .13, .15, 285, 2500, .007, 26)
    elif cue == "slash":
        mix.noise(0, .206, .22, 270, 2050, .072, 9, sweep=-.12)
        mix.noise(.041, .143, .24, 1500, 6400, .035, 16, sweep=.16)
        mix.tone(.055, .17, .12, 3090*color, 1400*color, 14, .024, 1.15)
        mix.metal(.082, .074, 1540*color, 25)
    elif cue == "hit":
        mix.thump(0, .53, 103*color, .50)
        mix.noise(.008, .125, .31, 420, 2400, .004, 22)
        mix.metal(.010, .08, 510*color, 45)
    elif cue == "nape":
        mix.thump(0, .48, 92*color, .62)
        mix.noise(.003, .125, .38, 730, 5100, .006, 24, sweep=-.22)
        mix.metal(.015, .25, 1370*color, 10)
        mix.tone(.023, .47, .14, 670*color, 764*color, 7.3, .020, .22)
        mix.tone(.073, .41, .10, 1190*color, 1130*color, 9.4, .018)
        mix.noise(.079, .41, .105, 870, 3800, .055, 7.8, wobble=18)
    elif cue in ("step", "heavy_step", "titan_impact"):
        heavy = cue != "step"
        mix.thump(0, .71, (43 if heavy else 67)*color, 1.23 if heavy else .66)
        mix.rubble(.012, 15 if heavy else 8, .38 if heavy else .18, .18)
        mix.noise(.025, .68 if heavy else .30, .21, 75, 420, .025, 5.4 if heavy else 12)
        if cue == "titan_impact":
            mix.noise(.003, .135, .48, 450, 4700, .004, 24)
            mix.thump(.053, .18, 113*color, .54)
        elif heavy:
            mix.thump(.107, .27, 52*color, .84)
    elif cue == "titan_swing":
        mix.noise(0, .34, .45, 90, 900*color, .099, 6.2, wobble=11*color)
        mix.noise(.078, .23, .23, 210, 1850, .055, 9.5, sweep=-.14)
        mix.tone(.035, .28, .15, 111*color, 55*color, 8.8, .065, 1.02)
    elif cue == "wall":
        mix.thump(0, .98, 42*color, 1.65)
        mix.noise(.008, .29, .55, 310, 3800, .003, 11)
        mix.thump(.117, .44, 55*color, 1.22)
        mix.thump(.31, .23, 71*color, .82)
        mix.rubble(.040, 42, 1.72, .46)
        mix.noise(.09, 2.15, .28, 48, 450, .055, 1.65, wobble=8.2)
        mix.noise(.14, 2.1, .11, 390, 2600, .165, 1.6, sweep=-.14, wobble=4.6)
    elif cue == "steam":
        mix.noise(0, 1.96, .38, 430, 5600*color, .079, 1.8, wobble=12.6, sweep=-.18)
        mix.noise(.032, 1.94, .24, 120, 940, .069, 2.2, wobble=7.9)
        mix.noise(.34, .81, .12, 1300, 7700, .16, 2.3, wobble=8)
    elif cue == "gas":
        mix.metal(0, .14, 1390*color, 51)
        mix.noise(.012, .325, .32, 700, 7400, .026, 7, wobble=35*color)
        mix.noise(.027, .27, .30, 230, 2700, .039, 8, wobble=18)
    elif cue == "steam_charge":
        mix.noise(0, 1.38, .42, 110, 980, 1.12, .25, wobble=10)
        mix.noise(.27, 1.11, .22, 990, 4600, .96, .15, sweep=.26)
        mix.tone(.044, 1.32, .24, 49, 103, .29, 1.04, 1.4)
    elif cue == "steam_jet":
        mix.thump(0, .57, 53, 1.15)
        mix.noise(0, 3.2, .36, 320, 5900, .052, .53, wobble=10.5, sweep=-.18)
        mix.noise(.029, 3.17, .32, 92, 1250, .079, .39, wobble=6.1)
        for start in (.46, 1.09, 1.69, 2.21):
            mix.noise(start, .75, .11, 1100, 6200, .13, 2, wobble=14)
        mix.samples *= np.clip((3.05 - mix.t) / .38, 0, 1)
    elif cue == "flare":
        # A quick report, a rising whistle, and a short crackling tail.
        mix.noise(0, .11, .64, 290, 4250, .003, 33)
        mix.tone(.002, .14, .32, 287*color, 112, 23, .006)
        mix.noise(.038, .64, .20, 750, 6200, .028, 4.2, wobble=24)
        mix.tone(.028, .553, .29, 530*color, 1490*color, 2.7, .037, .32)
        mix.tone(.046, .433, .075, 990*color, 2570*color, 4.5, .031, .18)
        for i in range(13):
            start = .19 + i*.044 + r.uniform(0, .030)
            mix.noise(start, .031, .23*np.exp(-i*.14), 1200, 7250, .002, 70)
    elif cue == "warning":
        # A physical struck bell with two hits and a long, inharmonic tail.
        for start, strength in ((.0, 1), (.69, .78)):
            mix.noise(start, .085, .13*strength, 400, 3700, .005, 27)
            for index, ratio in enumerate((.51, 1, 1.19, 1.50, 1.98, 2.56, 2.99, 3.75)):
                f = 443*ratio*color
                mix.tone(start, 2.14, strength*.40/(index+1)**.60, f*1.003, f, 1.2+index*.6, .009)


def main(only=None):
    OUT.mkdir(parents=True, exist_ok=True)
    audit = []
    for index, (cue, (duration, count, peak)) in enumerate(CUES.items()):
        if only is not None and cue != only:
            continue
        for variant in range(count):
            mix = Mix(duration, 51371 + index*193 + variant*6983)
            design(cue, mix)
            signal = np.tanh(mix.samples * 1.18)
            signal *= np.minimum(np.clip(mix.t / .004, 0, 1), np.clip((duration - mix.t) / .025, 0, 1))
            signal *= peak / max(.00001, np.abs(signal).max())
            name = cue + (f"_{variant + 1}" if variant else "") + ".wav"
            data = np.rint(signal * 32767).astype("<i2")
            with wave.open(str(OUT / name), "wb") as output:
                output.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
                output.writeframes(data.tobytes())
            audit.append({"file": name, "seconds": duration, "peak": round(float(np.abs(signal).max()), 4),
                          "rms": round(float(np.sqrt(np.mean(signal**2))), 5)})
    if only is None:
        (ROOT / "artifacts/audio-assets.json").write_text(json.dumps(audit, indent=2) + "\n", encoding="utf-8")
    print(f"Rendered {len(audit)} original effects.")


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cue", choices=CUES, help="Render a single cue without replacing other WAVs.")
    main(parser.parse_args().cue)
