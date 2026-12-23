#!/usr/bin/env python3
"""Writes the sound of the native app's cooking timer notification.

The same chime as js/cooking.js (three rising notes that ring out into each other), again after
5 and 10 seconds. iOS plays at most 30 seconds of a notification sound; 8 kHz is plenty for
notes below 1 kHz and keeps the file small.
"""

import math
import struct
import wave
from pathlib import Path

RATE = 8000
NOTES_HZ = (660, 880, 990)
VOLUME = 0.6  # the ringing notes overlap: their sum stays below full scale
NOTES = [(again + i * 0.18, hz) for again in (0, 5, 10) for i, hz in enumerate(NOTES_HZ)]
RISE_SECONDS = 0.02
NOTE_SECONDS = 0.9
QUIETEST = 0.0025  # where a note ends, as a share of its peak
TARGET = (
    Path(__file__).parent.parent
    / "src/DAOlicious.App/Platforms/Android/Resources/raw/timer.wav"
)


def sample(second: float) -> float:
    total = 0.0
    for start, hz in NOTES:
        at = second - start
        if 0 <= at < NOTE_SECONDS:
            ringing = max(at - RISE_SECONDS, 0) / (NOTE_SECONDS - RISE_SECONDS)
            fade = min(at / RISE_SECONDS, 1) * QUIETEST**ringing
            total += VOLUME * fade * math.sin(2 * math.pi * hz * at)
    return total


def main() -> None:
    count = int((NOTES[-1][0] + NOTE_SECONDS) * RATE)
    frames = b"".join(struct.pack("<h", round(sample(i / RATE) * 32767)) for i in range(count))
    with wave.open(str(TARGET), "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes(frames)


if __name__ == "__main__":
    main()
