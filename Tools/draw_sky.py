"""마을을 둘러싼 하늘 그림. 앞(+Z)은 해 지기 직전의 분홍 구름, 뒤(-Z)는 어슴푸레한 푸른 하늘이다.

유니티의 Skybox/Panoramic 셰이더가 읽는 배치(가로가 한 바퀴, 세로가 위아래)로 그린다.
실행: <블렌더 폴더>/5.2/python/bin/python.exe Tools/draw_sky.py
"""
import struct
import zlib
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parent.parent / "Assets/Art/Sky/Sky.png"
WIDTH, HEIGHT = 1024, 512  # 번진 색뿐이라 이만큼이면 된다.
BLUR = 17.5, 5.5  # 구름을 가로와 세로로 번지게 하는 정도 (화소)
LOWEST = HEIGHT * 100 // 180  # 이보다 아래는 땅에 가려 보이지 않아, 마지막 줄을 그대로 늘인다.
STRIPS = 8  # 나누어 동시에 그리는 조각 수
random = np.random.default_rng(25)
LATTICE = random.random((64, 64, 64), dtype=np.float32)

# 높이(도)에 따른 하늘색. 앞과 뒤.
FRONT = [(-90, "C9A3C4"), (0, "FBC4A6"), (7, "F5A6AC"), (18, "D98FBE"), (34, "A583CB"), (58, "7272B8"), (90, "56609F")]
BACK = [(-90, "4A5890"), (0, "7583B8"), (9, "5F6EA9"), (26, "475595"), (55, "3C4987"), (90, "56609F")]
# 구름의 밝은 쪽과 그늘 쪽
FRONT_CLOUD, BACK_CLOUD = ("FFC9BE", "A97CC0"), ("7C88BE", "4C5997")


def rgb(color):
    return np.array([int(color[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


def gradient(stops, height):
    heights = [h for h, _ in stops]
    colors = np.array([rgb(c) for _, c in stops])
    return np.stack([np.interp(height, heights, colors[:, i]) for i in range(3)], -1)


def noise(x, y, z):
    cells = [np.floor(v).astype(int) for v in (x, y, z)]
    fx, fy, fz = [(f := v - c) * f * (3 - 2 * f) for v, c in zip((x, y, z), cells)]
    at = lambda dx, dy, dz: LATTICE[(cells[0] + dx) % 64, (cells[1] + dy) % 64, (cells[2] + dz) % 64]
    near = (at(0, 0, 0) * (1 - fx) + at(1, 0, 0) * fx) * (1 - fy) + (at(0, 1, 0) * (1 - fx) + at(1, 1, 0) * fx) * fy
    far = (at(0, 0, 1) * (1 - fx) + at(1, 0, 1) * fx) * (1 - fy) + (at(0, 1, 1) * (1 - fx) + at(1, 1, 1) * fx) * fy
    return near * (1 - fz) + far * fz


def layers(x, y, z, count):
    total, weight, size = 0, 0.5, 1
    for i in range(count):
        total = total + weight * noise(x * size + 17 * i, y * size + 5 * i, z * size + 29 * i)
        weight, size = weight / 2, size * 2.1
    return total / (1 - 0.5 ** count)


smooth = lambda a, b, v: (t := np.clip((v - a) / (b - a), 0, 1)) * t * (3 - 2 * t)
mix = lambda a, b, t: a + (b - a) * t[..., None]

def draw(strip):
    rows = np.array_split(np.arange(LOWEST), STRIPS)[strip]
    column, row = np.meshgrid((np.arange(WIDTH, dtype=np.float32) + 0.5) / WIDTH, (rows.astype(np.float32) + 0.5) / HEIGHT)
    around = (0.5 - column) * 2 * np.pi
    up = np.pi / 2 - row * np.pi
    x, z = np.cos(around), np.sin(around)
    height = np.degrees(up)

    # 옆 하늘 전체에 걸쳐 앞에서 뒤로 천천히 섞는다. 경계가 곧은 선이 되지 않게 구름 결로 흔든다.
    drift = layers(x * 1.6 + 9, up * 2.5, z * 1.6 + 9, 3) - 0.5
    front = np.clip(0.5 + 0.55 * z + 0.3 * drift, 0, 1)

    sky = mix(gradient(BACK, height), gradient(FRONT, height), front)


    def cloud(raise_by, seed, width, thickness):
        """가로로 길게 누운 구름의 짙기. raise_by만큼 위쪽 하늘을 본다."""
        h = up + raise_by
        # 붓질처럼 가장자리를 가로로 흐트러뜨린다.
        stroke = (noise(x * 30 + seed, h * 130, z * 30) - 0.5) * 0.035
        return layers(x * width + seed, (h + stroke) * thickness, z * width + seed, 5)


    for seed, width, thickness, cover, low, high in [(3, 1.5, 6.5, 0.50, 14, 62), (40, 2.3, 11, 0.50, 4, 34)]:
        body = cloud(0, seed, width, thickness)
        amount = smooth(cover, cover + 0.13, body) * smooth(low - 8, low + 6, height) * (1 - smooth(high - 14, high + 10, height))
        # 해가 낮아 구름의 아래쪽이 밝다.
        lit = smooth(-0.05, 0.09, body - cloud(-0.045, seed, width, thickness))
        lit = 0.55 * lit + 0.45 * smooth(0.32, 0.72, lit)
        tone = mix(mix(rgb(BACK_CLOUD[1]), rgb(BACK_CLOUD[0]), lit), mix(rgb(FRONT_CLOUD[1]), rgb(FRONT_CLOUD[0]), lit), front)
        sky = mix(sky, tone, amount * (0.45 + 0.45 * front))

    # 멀리 보이는 눈 언덕 두 겹
    for seed, base, rise, near_front, near_back in [(60, 1.2, 5.5, "D9A9C6", "6474AE"), (80, -0.6, 4.2, "BE9AC8", "5161A0")]:
        ridge = base + rise * layers(x * 2.2 + seed, 0 * x + seed, z * 2.2 + seed, 4)
        hill = mix(np.broadcast_to(rgb(near_back), sky.shape), np.broadcast_to(rgb(near_front), sky.shape), front)
        sky = mix(sky, hill, smooth(-0.12, 0.12, ridge - height))
    return sky.astype(np.float32)


def blur(picture):
    """붓 자국을 지우고 색만 남긴다. 가로는 한 바퀴 돌아 이어진다."""
    waves = np.fft.rfftfreq(WIDTH)
    picture = np.fft.irfft(np.fft.rfft(picture, axis=1) * np.exp(-2 * (np.pi * BLUR[0] * waves) ** 2)[None, :, None], WIDTH, axis=1)
    reach = int(BLUR[1] * 3)
    weights = np.exp(-0.5 * (np.arange(-reach, reach + 1) / BLUR[1]) ** 2)
    padded = np.pad(picture, ((reach, reach), (0, 0), (0, 0)), "edge")
    return sum(w * padded[i:i + len(picture)] for i, w in enumerate(weights / weights.sum()))


if __name__ == "__main__":
    with ProcessPoolExecutor(STRIPS) as workers:
        sky = np.concatenate(list(workers.map(draw, range(STRIPS))))
    sky = blur(sky)
    # 색 띠가 보이지 않게 아주 작은 얼룩을 섞는다.
    pixels = np.clip(sky * 255 + random.random(sky.shape), 0, 255).astype(np.uint8)
    lines = [b"\0" + line.tobytes() for line in pixels]
    lines += [lines[-1]] * (HEIGHT - LOWEST)
    chunk = lambda kind, body: struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", WIDTH, HEIGHT, 8, 2, 0, 0, 0))
                    + chunk(b"IDAT", zlib.compress(b"".join(lines), 6)) + chunk(b"IEND", b""))
