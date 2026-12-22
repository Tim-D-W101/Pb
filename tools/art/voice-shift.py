#!/usr/bin/env python3
"""Makes another man's voice out of one the game already has, for nothing: every line of one voice, its pitch and the
size of its throat (the formants) moved apart from each other by a little, so it is heard as another man and not as a
sped-up tape, with its own pace and a little of its own tone.

  tools/art/voice-shift.py <new-voice> <from-voice> --pitch=1.12 --formant=1.08 [--pace=1] [--tone="ffmpeg filters"]

--pitch and --formant are ratios (1.12: twelve per cent up). Keep both under about fifteen per cent either way: past
that it stops sounding like a person. --pace is how fast it speaks. Each line (game/art/voices/<from>_<words>.ogg) is
written as <new>_<words>.ogg at -1 dB peak, over whatever was there, and the voice's record in game/data/assets.jsonc is
replaced. Prints the median pitch of both voices, shouting as the lines do. Needs ffmpeg (with rubberband) and numpy.
Then listen, or have tools/art/voice-check.py listen, and run godot --import.
"""
import pathlib
import subprocess
import sys

import numpy as np

import records

VOICES = pathlib.Path(__file__).resolve().parents[2] / "game" / "art" / "voices"
RATE = 24000


def samples(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"],
                         check=True, capture_output=True, stdin=subprocess.DEVNULL).stdout
    return np.frombuffer(raw, np.float32)


def pitches(x):
    """The pitch (Hz) of each voiced 40 ms of a line, by autocorrelation."""
    n, hop = int(0.04 * RATE), int(0.01 * RATE)
    frames = [x[i:i + n] for i in range(0, len(x) - n, hop)]
    if not frames:
        return []
    loud = [float(np.sqrt(np.mean(f * f))) for f in frames]
    window = np.hanning(n)
    shape = np.fft.irfft(np.abs(np.fft.rfft(window, 4 * n)) ** 2)
    found = []
    for frame, level in zip(frames, loud):
        if level < 0.2 * max(loud):
            continue
        spectrum = np.abs(np.fft.rfft((frame - frame.mean()) * window, 4 * n)) ** 2
        auto = np.fft.irfft(spectrum)
        auto = auto / auto[0] / (shape / shape[0] + 1e-9)
        low, high = RATE // 400, RATE // 60
        part = auto[low:high]
        best = int(part.argmax())
        # The shortest lag nearly as good as the best: the voice's own pitch, not an octave under it.
        for q in range(1, len(part) - 1):
            if part[q] > 0.85 * part[best] and part[q] >= part[q - 1] and part[q] >= part[q + 1]:
                best = q
                break
        if part[best] > 0.6:
            found.append(RATE / (low + best))
    return found


def median_pitch(files):
    return float(np.median([p for f in files for p in pitches(samples(f))]))


def main():
    names = [a for a in sys.argv[1:] if not a.startswith("--")]
    options = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--") and "=" in a)
    if len(names) != 2:
        sys.exit(__doc__)
    new, old = names
    pitch, formant, pace = (float(options.get(k, 1)) for k in ("pitch", "formant", "pace"))
    tone = options.get("tone", "")
    lines = sorted(VOICES.glob(f"{old}_*.ogg"))
    if not lines:
        sys.exit(f"no lines of {old} in {VOICES}")
    # The two are read before anything is written: a voice can be made from itself.
    before = median_pitch(lines)
    files, seconds = [], 0.0
    for line in lines:
        # Played faster, pitch and formants rise together; the stretch then puts the pitch and the length where they
        # belong and leaves the formants where the first step took them.
        chain = [f"asetrate={round(RATE * formant)}", "aresample=48000",
                 f"rubberband=tempo={pace / formant:.5f}:pitch={pitch / formant:.5f}:formant=preserved:pitchq=quality"]
        if tone:
            chain.append(tone)
        chain.append(f"aresample={RATE}")
        shifted = subprocess.run(["ffmpeg", "-v", "error", "-i", str(line), "-af", ",".join(chain), "-f", "f32le", "-ac", "1", "-"],
                                 check=True, capture_output=True, stdin=subprocess.DEVNULL).stdout
        x = np.frombuffer(shifted, np.float32)
        x = x * (10 ** (-1 / 20) / max(float(np.abs(x).max()), 1e-6))
        path = VOICES / f"{new}_{line.name[len(old) + 1:]}"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-c:a", "libvorbis",
                        "-q:a", "4", str(path)], check=True, input=x.tobytes())
        files.append(f"res://art/voices/{path.name}")
        seconds += len(x) / RATE
    after = median_pitch([VOICES / pathlib.PurePosixPath(f).name for f in files])
    command = f"tools/art/voice-shift.py {new} {old} --pitch={pitch:g} --formant={formant:g} --pace={pace:g}" + (f' --tone="{tone}"' if tone else "")
    records.put("voice", new, "tools/art/voice-shift.py",
                f"{old}'s lines moved to another man's pitch and build: {command}", files,
                f"{len(files)} lines, {seconds:.1f} s in all, each to −1 dB peak; median pitch {after:.0f} Hz shouting ({old} {before:.0f} Hz)")
    print(f"VOICE {new}: {len(files)} lines from {old}, {seconds:.1f} s; median pitch {before:.0f} -> {after:.0f} Hz")


main()
