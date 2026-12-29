"""버튼과 창에서 나는 짧은 소리를 만들어 Assets/Audio에 저장한다.

실행: <블렌더 폴더>/5.2/python/bin/python.exe Tools/make_ui_sounds.py
"""
import math
import struct
import wave
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / "Assets/Audio"
RATE = 48000
PEAK = 0.7
OVERTONES = (1.0, 0.3, 0.12)  # 기본음과 두 배, 세 배 높이의 크기


def pop(start, end, length, loudness=1.0):
    """start에서 end 높이(Hz)로 미끄러져 올라가며 금방 사라지는 소리."""
    samples, phase = [], 0.0
    for i in range(int(length * RATE)):
        t = i / RATE
        phase += 2 * math.pi * (start + (end - start) * t / length) / RATE
        rise = min(t / 0.004, 1.0)  # 처음을 살짝 눌러 "틱" 하는 잡음을 막는다.
        fall = math.exp(-5.0 * t / length) * min((length - t) / 0.008, 1.0)
        samples.append(loudness * rise * fall * sum(a * math.sin(phase * (k + 1)) for k, a in enumerate(OVERTONES)))
    return samples


def save(name, *parts):
    """parts는 (시작하는 때, 소리)."""
    mixed = [0.0] * max(int(at * RATE) + len(sound) for at, sound in parts)
    for at, sound in parts:
        for i, value in enumerate(sound):
            mixed[int(at * RATE) + i] += value
    scale = PEAK * 32767 / max(abs(value) for value in mixed)
    with wave.open(str(OUT / (name + ".wav")), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(b"".join(struct.pack("<h", round(value * scale)) for value in mixed))


save("UiTap", (0.0, pop(640, 900, 0.09)))
save("UiOpen", (0.0, pop(560, 740, 0.09, 0.7)), (0.075, pop(840, 1120, 0.13)))
