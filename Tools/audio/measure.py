#!/usr/bin/env python3
"""Measure every source audio clip used by the project and write a Markdown report."""

from __future__ import annotations

import argparse
import json
import math
import os
import subprocess
import tempfile
from pathlib import Path

import numpy as np
import pyloudnorm as pyln
from scipy.ndimage import maximum_filter1d, uniform_filter1d
import soundfile as sf


ROOT = Path(__file__).resolve().parents[2]
AUDIO_ROOTS = (ROOT / "Assets" / "_Project" / "Audio", ROOT / "Assets" / "_Project" / "Resources")
EXTENSIONS = {".aif", ".aiff", ".flac", ".mp3", ".ogg", ".wav"}
SILENCE_FLOOR = 0.001


def decode(path: Path) -> tuple[np.ndarray, int]:
    try:
        samples, rate = sf.read(path, dtype="float32", always_2d=True)
        return samples, rate
    except (RuntimeError, sf.LibsndfileError):
        probe = subprocess.run(
            ["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries",
             "stream=sample_rate,channels", "-of", "json", str(path)],
            check=True, capture_output=True, text=True,
        )
        stream = json.loads(probe.stdout)["streams"][0]
        rate = int(stream["sample_rate"])
        channels = int(stream["channels"])
        raw = subprocess.run(
            ["ffmpeg", "-v", "error", "-i", str(path), "-f", "f32le",
             "-acodec", "pcm_f32le", "-"],
            check=True, capture_output=True,
        ).stdout
        samples = np.frombuffer(raw, dtype="<f4")
        return samples.reshape((-1, channels)), rate


def db(value: float) -> float:
    return 20.0 * math.log10(max(value, 1e-12))


def seam_difference(samples: np.ndarray, rate: int) -> float:
    edge = max(1, round(rate * 0.005))
    count = max(1, min(edge, len(samples) // 2))
    first = samples[:count].astype(np.float64)
    last = samples[-count:].astype(np.float64)
    return db(float(np.sqrt(np.mean(np.square(first - last)))))


def loudness(samples, rate):
    # BS.1770 uses 400 ms windows. Pad shorter transients with silence.
    if len(samples) < round(rate * .4):
        samples = np.pad(samples, ((0, round(rate * .4) - len(samples)), (0, 0)))
    return float(pyln.Meter(rate).integrated_loudness(samples))


def loop(path):
    return "loop" in path.stem or path.stem.startswith(("drone_dark", "marsh_frogs", "forest_leaves", "forest_branch"))


def target(path):
    if path.parent.name == "Footsteps":
        return -26
    if "war_drum" in path.stem:
        return -18
    if path.stem.startswith(("sketchbook_", "ui_")):
        return -24
    if loop(path) and path.parent.name in ("Ambience", "Weather", "Cultists"):
        return -30
    return -20


def measure(path: Path, source=None) -> dict[str, object]:
    samples, rate = decode(source or path)
    if samples.size == 0:
        raise ValueError("empty audio stream")
    peak = float(np.max(np.abs(samples)))
    rms = float(np.sqrt(np.mean(np.square(samples, dtype=np.float64))))
    active = np.flatnonzero(np.max(np.abs(samples), axis=1) >= SILENCE_FLOOR)
    silence = float(active[0] / rate) if active.size else float(len(samples) / rate)
    row: dict[str, object] = {
        "path": path.relative_to(ROOT).as_posix(),
        "seconds": len(samples) / rate,
        "channels": samples.shape[1],
        "rms_dbfs": db(rms),
        "peak_dbfs": db(peak),
        "silence": silence,
        "loop": loop(path),
        "lufs": loudness(samples, rate),
        "seam_5ms": None,
        "spectrum_200ms": None,
    }
    if row["loop"]:
        window = max(2, round(rate * 0.2))
        row["seam_5ms"] = seam_difference(samples, rate)

        width = min(window, len(samples) // 2)
        first_spectrum = np.abs(np.fft.rfft(samples[:width].mean(axis=1)))
        last_spectrum = np.abs(np.fft.rfft(samples[-width:].mean(axis=1)))
        first_total = max(float(first_spectrum.sum()), 1e-12)
        last_total = max(float(last_spectrum.sum()), 1e-12)
        row["spectrum_200ms"] = float(
            0.5 * np.abs(first_spectrum / first_total - last_spectrum / last_total).sum()
        )
    return row


def write_audio(path: Path, samples: np.ndarray, rate: int) -> None:
    wav_fd, wav_name = tempfile.mkstemp(suffix=".wav", dir=path.parent)
    os.close(wav_fd)
    target_fd, target_name = tempfile.mkstemp(suffix=path.suffix, dir=path.parent)
    os.close(target_fd)
    wav_path = Path(wav_name)
    target_path = Path(target_name)
    try:
        sf.write(wav_path, samples, rate, subtype="PCM_24")
        if path.suffix.lower() == ".wav":
            os.replace(wav_path, target_path)
        else:
            codec = {
                ".ogg": ["-c:a", "libvorbis", "-q:a", "5"],
                ".mp3": ["-c:a", "libmp3lame", "-q:a", "2"],
                ".flac": ["-c:a", "flac"],
                ".aif": ["-c:a", "pcm_s24be"],
                ".aiff": ["-c:a", "pcm_s24be"],
            }[path.suffix.lower()]
            subprocess.run(
                ["ffmpeg", "-y", "-v", "error", "-i", str(wav_path), *codec, str(target_path)],
                check=True, capture_output=True,
            )
        os.replace(target_path, path)
    finally:
        wav_path.unlink(missing_ok=True)
        target_path.unlink(missing_ok=True)



def join_loop(x, rate, rhythm):
    # Keep the downbeat and the exact period of percussion loops.
    n = min(round(rate * (.004 if rhythm else .20)), len(x) // 4)
    angle = np.linspace(0, np.pi / 2, n, dtype=np.float32)[:, None]
    if rhythm:
        x = np.concatenate((x, x[-n:][::-1]))
    blend = x[-n:] * np.cos(angle) + x[:n] * np.sin(angle)
    x = np.concatenate((blend, x[n:-n]))
    if rhythm:
        # Same quiet boundary for both drum layers, keeping them in phase.
        return np.roll(x, -round(.855 * rate), axis=0)
    # Move the file boundary to a quiet continuous stretch, away from the join.
    w = round(.005 * rate)
    shifts = range(n + w, min(len(x) - w, n + rate), max(1, w // 2))
    cut = min(shifts, key=lambda i: np.mean((x[i-w:i] - x[i:i+w]) ** 2))
    return np.roll(x, -cut, axis=0)


def master(path, dest):
    x, rate = decode(path)
    if not path.stem.startswith(("wind_", "drone_", "rain_", "night_", "marsh_", "war_drum", "horde_", "heartbeat_")):
        x = x.mean(axis=1, keepdims=True)
    if loop(path):
        x = join_loop(x, rate, target(path) == -18 or "heartbeat" in path.stem)
    else:
        start = np.flatnonzero(np.max(np.abs(x), axis=1) >= SILENCE_FLOOR)[0]
        if start > rate * .02:
            x = x[max(0, start - round(.003 * rate)):]
    ceiling = .80
    for attempt in range(6):
        y = x * 10 ** ((target(path) - loudness(x, rate)) / 20)
        # Linked lookahead limiter. The wider max window bounds the smoothed gain.
        w = round(rate * .005)
        for _ in range(15):
            if np.max(np.abs(y)) <= ceiling:
                break
            envelope = maximum_filter1d(np.max(np.abs(y), axis=1), 2*w+1)
            gain = uniform_filter1d(ceiling / np.maximum(envelope, ceiling), w)
            y *= gain[:, None]
            delta = target(path) - loudness(y, rate)
            if delta < .15:
                break
            y *= 10 ** (delta / 20)
        y *= min(1, ceiling / np.max(np.abs(y)))
        write_audio(dest, y, rate)
        row = measure(path, dest)
        if row["peak_dbfs"] > -1:
            ceiling *= 10 ** ((-1.6 - row["peak_dbfs"]) / 20)
        elif not loop(path) and row["silence"] > .02:
            x = x[round((row["silence"] - .003) * rate):]
        else:
            return row
    raise ValueError(f"Check peak and attack of {path}")


def report(before, after):
    lines = [
        "# Pomiary audio przed i po obróbce", "",
        f"Zmierzono {len(after)} plików po dekodowaniu. Strzałka prowadzi od źródła do wyniku.",
        "Głośność zintegrowana BS.1770 (zdarzenia krótsze niż 400 ms dopełnione ciszą). "
        "Cisza do pierwszej próbki ≥ −60 dBFS. Szczyt próbkowy, bez miksu Unity.",
        "Pętle mają przenikanie sin/cos (200 ms, w rytmicznych 4 ms z zachowaniem okresu). "
        "Szew to RMS różnicy skrajnych 5 ms, widmo to odległość TV widm amplitudowych 200 ms. "
        "Różnica okien szumu występuje także w ciągłym nagraniu.",
        "", "Odtwarzanie z plików źródłowych w Git LFS sprzed obróbki (c7bb1c4) wymaga "
        "numpy, scipy, pyloudnorm, soundfile i FFmpeg. Użyj `python Tools/audio/measure.py --apply` "
        "na kopii źródeł. Bez --apply skrypt tylko mierzy i zapisuje wynik w Logs.", "",
        "| Plik | cel LUFS | s | kanały | LUFS | RMS dBFS | szczyt dBFS | cisza ms | szew dBFS | widmo |",
        "|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|",
    ]
    for name, row in sorted(after.items()):
        def values(r):
            return [f"{r['seconds']:.3f}", str(r["channels"]), f"{r['lufs']:.1f}",
                    f"{r['rms_dbfs']:.1f}", f"{r['peak_dbfs']:.1f}", f"{1000*r['silence']:.1f}",
                    f"{r['seam_5ms']:.1f}" if r["loop"] else "—",
                    f"{r['spectrum_200ms']:.3f}" if r["loop"] else "—"]
        cells = values(row)
        if name in before:
            cells = [a if a == b else f"{a} → {b}" for a, b in zip(values(before[name]), cells)]
        lines.append(f"| `{name}` | {target(Path(name))} | " + " | ".join(cells) + " |")
    return "\n".join(lines) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--only", type=Path, action="append", default=[])
    parser.add_argument("--apply", action="store_true")
    parser.add_argument("--baseline", type=Path, help="Reuse saved source measurements")
    args = parser.parse_args()
    files = sorted(path for root in AUDIO_ROOTS for path in root.rglob("*")
                   if path.suffix.lower() in EXTENSIONS)
    before = json.loads(args.baseline.read_text()) if args.baseline else {}
    after = {}
    (ROOT / "Logs").mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=ROOT / "Logs") as folder:
        for path in files:
            name = path.relative_to(ROOT).as_posix()
            if args.apply and (not args.only or any(path.is_relative_to((ROOT / d).resolve()) for d in args.only)):
                before.setdefault(name, measure(path))
                dest = Path(folder) / path.name
                after[name] = master(path, dest)
                os.replace(dest, path)
            else:
                after[name] = measure(path)
    output = args.output or ROOT / ("docs/audio-pomiar.md" if args.apply else "Logs/audio-pomiar.md")
    output.write_text(report(before, after), encoding="utf-8")
    if args.apply:
        (ROOT / "Logs/audio-source.json").write_text(json.dumps(before))
    print(f"measured={len(after)} report={output}")


if __name__ == "__main__":
    main()
