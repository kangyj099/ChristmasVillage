"""눈송이, 성냥 불꽃, 글자를 이루는 불빛 그림을 그린다. 색은 게임에서 곱한다.

실행: <블렌더 폴더>/5.2/python/bin/python.exe Tools/draw_dots.py
"""
import struct
import zlib
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parent.parent / "Assets/Art/Effects"
SIZE = 128

y, x = (np.mgrid[0:SIZE, 0:SIZE] + 0.5) / SIZE * 2 - 1
distance = np.hypot(x, y)


def falloff(start, end):
    t = np.clip((end - distance) / (end - start), 0, 1)
    return t * t * (3 - 2 * t)


def save(name, color, alpha):
    pixels = np.round(np.dstack([color, alpha]) * 255).astype(np.uint8)
    rows = b"".join(b"\0" + row.tobytes() for row in pixels)
    chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    (OUT / name).write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", SIZE, SIZE, 8, 6, 0, 0, 0))
                             + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))


OUT.mkdir(parents=True, exist_ok=True)
save("Snowflake.png", np.ones((SIZE, SIZE, 3)), falloff(0.35, 0.95))


def drop(bottom, top, width):
    """아래가 둥글고 위가 뾰족한 불꽃 모양. 안쪽이 1이다."""
    up = np.clip((-y - bottom) / (top - bottom), 0, 1)
    half = width * np.sqrt(up) * (1 - up) ** 0.8 * 2
    return np.clip((half - np.abs(x + 0.05 * np.sin(up * 5))) / 0.05, 0, 1) * ((-y > bottom) & (-y < top))


flame, haze = np.zeros((SIZE, SIZE, 3)), falloff(0.0, 1.0) * 0.45
flame[:] = (1, 0.62, 0.25)
alpha = haze
for bottom, top, width, color in ((-0.62, 0.86, 0.36, (0.98, 0.52, 0.2)), (-0.56, 0.5, 0.26, (1, 0.77, 0.32)), (-0.5, 0.12, 0.15, (1, 0.96, 0.76))):
    inside = drop(bottom, top, width)
    flame = flame * (1 - inside[..., None]) + np.array(color) * inside[..., None]
    alpha = np.maximum(alpha, inside)
save("Flame.png", flame, alpha)

# 글자를 이루는 불빛 알. 테두리 없이 서서히 사라지고, 밝은 하늘에 묻히지 않게 바깥으로 갈수록 색이 조금 진해진다.
inner = falloff(0.2, 0.9)[..., None]
save("Bulb.png", inner + (1 - inner) * np.array((0.9, 0.66, 0.36)), falloff(0.3, 1.0))

# 불빛이 켜질 때 둘레에 피는 막대 불꽃. 가는 줄기 끝에 알갱이가 하나씩 달렸다.
sparkle = np.zeros((SIZE, SIZE))
for i, reach in enumerate((0.9, 0.62, 0.8, 0.68, 0.88, 0.6, 0.78, 0.66, 0.84)):
    turn = 2 * np.pi * i / 9
    along, side = x * np.cos(turn) + y * np.sin(turn), np.abs(y * np.cos(turn) - x * np.sin(turn))
    stem = np.clip((0.022 - side) / 0.02 + 0.5, 0, 1) * np.clip((along - 0.3) / 0.25, 0, 1) * (along < reach)
    sparkle = np.maximum(sparkle, np.maximum(stem * 0.8, np.clip((0.05 - np.hypot(along - reach, side)) / 0.03 + 0.5, 0, 1)))
save("Sparkle.png", np.ones((SIZE, SIZE, 3)), sparkle)
