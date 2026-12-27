"""동화풍 셰이더가 명암 경계를 흐트러뜨릴 때 쓰는 붓 자국 무늬를 그린다. 사방으로 이어 붙여도 이음새가 없다.

실행: <블렌더 폴더>/5.2/python/bin/python.exe Tools/draw_brush.py
"""
import struct
import zlib
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parent.parent / "Assets/Art/Shaders/Brush.png"
SIZE, STROKES = 512, 900
random = np.random.default_rng(12)

y, x = np.mgrid[0:SIZE, 0:SIZE].astype(float)
paint = np.full((SIZE, SIZE), 0.5)
for _ in range(STROKES):
    length, width = random.uniform(45, 95), random.uniform(8, 17)
    angle = np.radians(random.normal(35, 22))
    # 그림 끝을 넘어간 획은 반대쪽에서 이어진다.
    dx = (x - random.uniform(0, SIZE) + SIZE / 2) % SIZE - SIZE / 2
    dy = (y - random.uniform(0, SIZE) + SIZE / 2) % SIZE - SIZE / 2
    along = (dx * np.cos(angle) + dy * np.sin(angle)) / length
    across = (dy * np.cos(angle) - dx * np.sin(angle)) / width
    across += 0.25 * along ** 2 * random.choice((-1, 1))
    bristles = np.interp(across, np.linspace(-1, 1, 14), random.uniform(-0.12, 0.12, 14))
    cover = np.clip((1 - np.hypot(along ** 2, across ** 2)) * 4, 0, 1) * random.uniform(0.5, 0.95)
    paint = paint * (1 - cover) + (random.uniform(0.1, 0.9) + bristles) * cover

# 밝기를 고르게 펴서 어느 자리나 평균이 0.5가 되게 한다.
order = paint.ravel().argsort().argsort().reshape(paint.shape) / paint.size
pixels = np.round((0.15 + 0.7 * order) * 255).astype(np.uint8)
rows = b"".join(b"\0" + row.tobytes() for row in pixels)
chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
OUT.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", SIZE, SIZE, 8, 0, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))
