"""Rebuild the original, offline stage cue samples; no third-party recordings.

Python standard library only. These procedural samples may be freely used,
modified and redistributed with or without Studio.
"""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 24000
OUT = Path(__file__).resolve().parents[1] / 'web' / 'sound-effects'
rng = random.Random(127)


def render(number, seconds, sample):
    values = [sample(i / RATE) for i in range(int(seconds * RATE))]
    peak = max(abs(x) for x in values) or 1
    # Peak at -4 dBFS; fade edges to prevent clicks.
    data = bytearray()
    for i, value in enumerate(values):
        fade = min(1, i / 240, (len(values) - 1 - i) / 480)
        data.extend(struct.pack('<h', round(20675 * value / peak * fade)))
    with wave.open(str(OUT / f'pad-{number}.wav'), 'wb') as target:
        target.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
        target.writeframes(data)


def sine(f, t):
    return math.sin(2 * math.pi * f * t)


def impact(t, when, f=160, decay=28):
    u = t - when
    return (sine(f, u) + .45 * sine(f * 2.37, u) + .25 * rng.uniform(-1, 1)) * math.exp(-decay * u) if 0 <= u < 1 else 0


def noise():
    return rng.uniform(-1, 1)


def thunder(t):
    envelope = min(1, t * 12) * math.exp(-t / 2)
    return envelope * (noise() * .2 + sine(42 + 8 * math.sin(t), t) * (.5 + .4 * sine(3, t)) + .3 * sine(65, t))


def bell(t, when, frequency):
    u = t - when
    return sum(sine(frequency * ratio, u) * math.exp(-u * (1.1 + i * .45)) / (i + 1) for i, ratio in enumerate([1, 2.76, 5.4, 8.93])) if u >= 0 else 0


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    render(1, 2, lambda t: sum(impact(t, x, 185, 35) for x in [.1, .42, .74]))
    render(2, 5, lambda t: (sine(440, t) + sine(480, t)) * (.65 + .35 * sine(20, t)) if t % 3 < 1.6 else 0)
    render(3, 3.5, lambda t: bell(t, .05, 659) + bell(t, .65, 523))
    render(4, 5, lambda t: sum(impact(t, .1 + i * .55, 90 + i % 2 * 30, 36) for i in range(9)))
    render(5, 8, lambda t: noise() * (.5 + .08 * sine(.7, t)) + (noise() * .25 if rng.random() < .03 else 0))
    render(6, 6, thunder)
    render(7, 8, lambda t: noise() * (.3 + .22 * sine(.23, t)) + .05 * sine(180 + 40 * math.sin(t), t))
    render(8, 6, lambda t: sine(2100 + 600 * math.sin(14 * t), t) * math.sin(math.pi * (t % .9) / .2) ** 2 if t % .9 < .2 else 0)
    render(9, 6, lambda t: sum(impact(t, i * .85 + offset, 65, 24) * gain for i in range(7) for offset, gain in [(0, 1), (.18, .65)]))
    render(10, 6, lambda t: sum(impact(t, i * .5, 1200 if i % 2 else 1600, 110) for i in range(12)))
    render(11, 6, lambda t: bell(t, .05, 330) + .6 * bell(t, 2.5, 330))
    claps = [(rng.uniform(.08, 4.8), rng.uniform(.4, 1)) for _ in range(110)]
    render(12, 5, lambda t: sum(gain * noise() * math.exp(-80 * (t - start)) for start, gain in claps if 0 <= t - start < .08))
    print(f'Generated 12 original WAV cues in {OUT}')
