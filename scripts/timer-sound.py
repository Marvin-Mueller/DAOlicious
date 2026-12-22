#!/usr/bin/env python3
"""Writes the sound of the native app's cooking timer notification.

The same three beeps as js/cooking.js, again after 5 and 10 seconds. iOS plays at most 30
seconds of a notification sound; 8 kHz is plenty for one 880 Hz tone and keeps the file small.
"""

import math
import struct
import wave
from pathlib import Path

RATE = 8000
TONE_HZ = 880
VOLUME = 0.8
STARTS = [again + beep * 0.4 for again in (0, 5, 10) for beep in range(3)]
BEEP_SECONDS = 0.3
TARGET = (
    Path(__file__).parent.parent
    / "src/DAOlicious.App/Platforms/Android/Resources/raw/timer.wav"
)


def sample(second: float) -> float:
    for start in STARTS:
        at = second - start
        if 0 <= at < BEEP_SECONDS:
            fade = min(at / 0.02, 1) * (1 - at / BEEP_SECONDS)
            return VOLUME * fade * math.sin(2 * math.pi * TONE_HZ * at)
    return 0


def main() -> None:
    count = int((STARTS[-1] + BEEP_SECONDS) * RATE)
    frames = b"".join(struct.pack("<h", round(sample(i / RATE) * 32767)) for i in range(count))
    with wave.open(str(TARGET), "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes(frames)


if __name__ == "__main__":
    main()
