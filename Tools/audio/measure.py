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


def measure(path: Path) -> dict[str, object]:
    samples, rate = decode(path)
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
        "loop": "loop" in path.stem.lower(),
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


def target_rms(path: Path) -> float:
    relative = path.relative_to(ROOT).as_posix().lower()
    if "/footsteps/" in relative:
        return -26.0
    if "war_drum" in path.stem.lower() or "horde_war" in path.stem.lower():
        return -18.0
    if "/ambience/" in relative or "/weather/" in relative:
        return -30.0
    if "/ui/" in relative or path.stem.startswith(("sketchbook_", "trader_coin_")):
        return -24.0
    if "/cultists/" in relative:
        return -30.0
    return -20.0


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


def process_audio(path: Path) -> float:
    samples, rate = decode(path)
    is_loop = "loop" in path.stem.lower()
    start = np.flatnonzero(np.max(np.abs(samples), axis=1) >= SILENCE_FLOOR)
    if not is_loop and start.size and start[0] / rate > 0.02:
        samples = samples[start[0]:]

    active_start = np.flatnonzero(np.max(np.abs(samples), axis=1) >= SILENCE_FLOOR)
    measured = samples[active_start[0]:] if active_start.size else samples
    rms = float(np.sqrt(np.mean(np.square(measured, dtype=np.float64))))
    peak = float(np.max(np.abs(samples)))
    desired_gain = target_rms(path) - db(rms)
    gain_db = max(-24.0, min(24.0, desired_gain, -1.0 - db(peak)))
    samples = samples * (10.0 ** (gain_db / 20.0))

    if is_loop and len(samples) > rate * 0.4 and seam_difference(samples, rate) > -35.0:
        count = min(round(rate * 0.2), len(samples) // 4)
        theta = np.linspace(0.0, math.pi / 2.0, count, endpoint=True, dtype=np.float64)
        overlap = (
            samples[-count:].astype(np.float64) * np.cos(theta[:, None])
            + samples[:count].astype(np.float64) * np.sin(theta[:, None])
        )
        samples = np.concatenate((samples[count:-count], overlap)).astype(np.float32)

    peak_after = float(np.max(np.abs(samples)))
    peak_gain_db = min(0.0, -1.0 - db(peak_after))
    if peak_gain_db < 0.0:
        samples *= 10.0 ** (peak_gain_db / 20.0)
        gain_db += peak_gain_db

    # Verify the decoded peak: lossy encoders may overshoot the PCM ceiling.
    for _ in range(4):
        write_audio(path, samples, rate)
        decoded, _ = decode(path)
        peak_db = db(float(np.max(np.abs(decoded))))
        if peak_db <= -1.0:
            break
        correction = -1.5 - peak_db
        samples *= 10.0 ** (correction / 20.0)
        gain_db += correction
    else:
        raise ValueError("Encoded peak above -1 dBFS")
    return gain_db


def format_db(value: float | None) -> str:
    return "—" if value is None else f"{value:.1f}"


def build_report(
    rows: list[dict[str, object]],
    errors: list[tuple[str, str]],
    after_rows: list[dict[str, object]] | None = None,
    gains: dict[str, float] | None = None,
) -> str:
    lines = [
        "# Pomiary audio",
        "",
        "Automatyczny pomiar źródeł w `Assets/_Project/Audio/` i `Assets/_Project/Resources/`.",
        "Poziom RMS/peak w dBFS; cisza początkowa liczona do progu −60 dBFS.",
        "Dla plików z `loop` w nazwie: RMS różnicy końcowych/początkowych 5 ms i różnica",
        "znormalizowanych widm (total variation 0–1) końcowych/początkowych 200 ms.",
        "",
        f"Zmierzone klipy: {len(rows)}; błędy dekodowania: {len(errors)}.",
        "",
        "| Plik | s | kanały | RMS dBFS | peak dBFS | cisza pocz. s | szew 5 ms dBFS | różnica widma 200 ms |",
        "| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |",
    ]
    after_by_path = {row["path"]: row for row in after_rows or []}
    for row in rows:
        after = after_by_path.get(row["path"])
        spectrum = "—" if row["spectrum_200ms"] is None else f"{row['spectrum_200ms']:.3f}"
        values = (
            f"{row['seconds']:.3f}", str(row["channels"]), f"{row['rms_dbfs']:.1f}",
            f"{row['peak_dbfs']:.1f}", f"{row['silence']:.3f}", format_db(row["seam_5ms"]), spectrum,
        )
        if after is not None:
            after_spectrum = "—" if after["spectrum_200ms"] is None else f"{after['spectrum_200ms']:.3f}"
            values = (
                f"{after['seconds']:.3f}", str(after["channels"]),
                f"{row['rms_dbfs']:.1f} → {after['rms_dbfs']:.1f}",
                f"{row['peak_dbfs']:.1f} → {after['peak_dbfs']:.1f}",
                f"{row['silence']:.3f} → {after['silence']:.3f}",
                f"{format_db(row['seam_5ms'])} → {format_db(after['seam_5ms'])}",
                f"{spectrum} → {after_spectrum}",
            )
        suffix = f" ({gains[row['path']]:+.1f} dB)" if gains and row["path"] in gains else ""
        lines.append(f"| `{row['path']}`{suffix} | " + " | ".join(values) + " |")
    if errors:
        lines.extend(["", "## Błędy dekodowania", ""])
        lines.extend(f"- `{path}`: {message}" for path, message in errors)
    if after_rows is None:
        lines.extend([
            "", "## Przed i po", "",
            "Uruchom `python Tools/audio/measure.py --apply`, aby zastosować wyrównanie RMS, "
            "ograniczenie peaków, crossfade pętli i skrócenie początkowej ciszy zdarzeń.",
            "",
        ])
    else:
        lines.extend([
            "", "## Przed i po", "",
            "Strzałka oznacza pomiar przed i po obróbce. Pozostałe pliki tylko zmierzono.", "",
            "Dla przetwarzanych plików RMS wyrównano do −30 dBFS dla tła, −26 dBFS dla kroków, −18 dBFS dla bębnów "
            "pościgu, −24 dBFS dla UI i −20 dBFS dla pozostałych zdarzeń, o ile pozwala "
            "ograniczenie peaków do −1 dBFS. Zysk jest ograniczony do −24…+24 dB. Dla pętli ze skokiem ponad −35 dBFS "
            "skrypt stosuje 200 ms przenikania o stałej mocy. W zdarzeniach usuwa ciszę początkową dłuższą niż 20 ms. "
            "Dźwięki przestrzenne są mono przez ustawienia importu Unity.",
            "",
        ])
    return "\n".join(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=ROOT / "docs" / "audio-pomiar.md")
    parser.add_argument("--only", type=Path, action="append", default=[],
                        help="restrict --apply to this project folder (repeatable), still measure all clips")
    parser.add_argument("--apply", action="store_true", help="apply the measured gain, trim and loop crossfade")
    args = parser.parse_args()
    output_path = args.output if args.output.is_absolute() else ROOT / args.output
    output_path = output_path.resolve()

    files = sorted({
        path for root in AUDIO_ROOTS if root.is_dir()
        for path in root.rglob("*")
        if path.is_file() and path.suffix.lower() in EXTENSIONS
    })
    rows: list[dict[str, object]] = []
    errors: list[tuple[str, str]] = []
    for path in files:
        try:
            rows.append(measure(path))
        except Exception as exc:
            errors.append((path.relative_to(ROOT).as_posix(), str(exc)))

    after_rows = None
    gains = None
    if args.apply:
        gains = {}
        after_rows = []
        for path in files:
            if args.only and not any(path.is_relative_to((ROOT / folder).resolve()) for folder in args.only):
                continue
            try:
                relative = path.relative_to(ROOT).as_posix()
                gains[relative] = process_audio(path)
                after_rows.append(measure(path))
            except Exception as exc:
                errors.append((path.relative_to(ROOT).as_posix(), str(exc)))

    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(build_report(rows, errors, after_rows, gains), encoding="utf-8")
    try:
        report_path = output_path.relative_to(ROOT)
    except ValueError:
        report_path = output_path
    print(f"measured={len(rows)} errors={len(errors)} report={report_path}")
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
