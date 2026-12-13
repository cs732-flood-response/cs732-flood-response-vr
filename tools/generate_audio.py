"""Procedurally generates every sound effect used by Flood Response (no third-party audio).

Output: 02_UnityProject/FloodResponseVR/Assets/Resources/Audio/*.wav (44.1 kHz, 16-bit mono).
Run from the repository root:  python tools/generate_audio.py
"""
from __future__ import annotations

import math
import wave
from pathlib import Path

import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parents[1] / "02_UnityProject" / "FloodResponseVR" / "Assets" / "Resources" / "Audio"


def write(name: str, samples: np.ndarray) -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    s = np.clip(samples, -1, 1)
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((s * 32767).astype("<i2").tobytes())
    print(f"  {name}.wav  {len(s)/SR:.2f}s")


def t(seconds: float) -> np.ndarray:
    return np.arange(int(SR * seconds)) / SR


def env(n: int, attack: float = 0.005, release: float = 0.08) -> np.ndarray:
    e = np.ones(n); a = int(SR * attack); r = int(SR * release)
    if a > 0: e[:a] = np.linspace(0, 1, a)
    if r > 0: e[-r:] = np.linspace(1, 0, r)
    return e


def tone(freq, seconds, kind="sine", vol=0.5):
    x = t(seconds)
    if kind == "square": y = np.sign(np.sin(2 * math.pi * freq * x))
    elif kind == "saw":  y = 2 * (x * freq - np.floor(0.5 + x * freq))
    else:                y = np.sin(2 * math.pi * freq * x)
    return y * env(len(x)) * vol


def lowpass(y: np.ndarray, cutoff: float) -> np.ndarray:
    rc = 1 / (2 * math.pi * cutoff); dt = 1 / SR; a = dt / (rc + dt)
    out = np.zeros_like(y); acc = 0.0
    for i, v in enumerate(y):
        acc += a * (v - acc); out[i] = acc
    return out


def main() -> None:
    print("Generating audio into", OUT)
    rng = np.random.default_rng(732)

    n = t(0.06)
    write("ui_click", (rng.uniform(-1, 1, len(n)) * np.exp(-n * 90)) * 0.5 + np.sin(2 * math.pi * 1800 * n) * np.exp(-n * 60) * 0.4)

    write("success_chime", np.concatenate([tone(f, 0.16, "sine", 0.45) for f in (523.25, 659.25, 783.99)] + [tone(1046.5, 0.45, "sine", 0.5)]))

    buzz = np.concatenate([tone(140, 0.18, "square", 0.25), np.zeros(int(SR * 0.06)), tone(120, 0.22, "square", 0.25)])
    write("error_buzz", lowpass(buzz, 900))

    # Sandbag thud: heavy low impact + grit
    x = t(0.45)
    thud = np.sin(2 * math.pi * 60 * x) * np.exp(-x * 18) * 0.9 + lowpass(rng.uniform(-1, 1, len(x)), 900) * np.exp(-x * 25) * 0.5
    write("sandbag_thud", thud)

    # Breaker click: sharp mechanical snap + metallic ring
    x = t(0.25)
    click = rng.uniform(-1, 1, len(x)) * np.exp(-x * 120) * 0.8 + np.sin(2 * math.pi * 2400 * x) * np.exp(-x * 40) * 0.3
    write("breaker_click", click)

    # Gate slide: metal rolling shutter
    x = t(0.8)
    slide = lowpass(rng.uniform(-1, 1, len(x)), 1800) * np.sin(math.pi * x / 0.8) * 0.45
    rattle = np.sin(2 * math.pi * 55 * x) * 0.15 * np.sin(2 * math.pi * 11 * x)
    write("gate_slide", slide + rattle)

    seq = [(523.25, .18), (659.25, .18), (783.99, .18), (1046.5, .35), (783.99, .15), (1046.5, .6)]
    write("mission_complete", lowpass(np.concatenate([tone(f, d, "sine", 0.45) + tone(f / 2, d, "saw", 0.08) for f, d in seq]), 4000))

    # Siren loop: slow wail 600->1100 Hz and back (2 s seamless)
    x = t(2.0)
    f = 850 + 250 * np.sin(2 * math.pi * 0.5 * x - math.pi / 2)
    phase = np.cumsum(2 * math.pi * f / SR)
    write("siren_loop", lowpass(np.sign(np.sin(phase)) * 0.18 + np.sin(phase) * 0.2, 3000))

    # Rain loop: layered filtered noise with slow modulation (6 s seamless)
    x = t(6.0)
    noise = rng.uniform(-1, 1, len(x))
    rain = lowpass(noise, 3500) * 0.35 + lowpass(noise, 600) * 0.25
    mod = 1 + 0.12 * np.sin(2 * math.pi * (1 / 6.0) * x)
    write("rain_loop", rain * mod * 0.8)

    # Thunder: long low rumble with decay
    x = t(3.5)
    rumble = lowpass(rng.uniform(-1, 1, len(x)), 120) * np.exp(-x * 1.1) * 3.0
    crack = lowpass(rng.uniform(-1, 1, len(x)), 1500) * np.exp(-x * 9) * 0.6
    write("thunder", np.clip(rumble + crack, -1, 1) * env(len(x), 0.01, 0.8))
    print("done")


if __name__ == "__main__":
    main()
