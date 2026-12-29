"""게임 화면 UI 그림을 그려 Assets/Art/UI에 저장한다. 길이는 1920x1080 화면 기준이고, 파일은 그 두 배 크기다.

실행: <블렌더 폴더>/5.2/python/bin/python.exe Tools/draw_ui.py
"""
import struct
import zlib
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parent.parent / "Assets/Art/UI"
SCALE = 2   # 화면 기준 길이 1에 들어가는 그림 점 수
SMOOTH = 3  # 가장자리를 매끈하게 하려고 더 크게 그렸다가 줄이는 배수

CREAM, CREAM_EDGE, GOLD, INK = "FFF6E3", "E9D3A8", "E3AE4C", "4A3A32"
RED, RED_DARK, GREEN, GREEN_DARK = "CF4A40", "952F2B", "4C8A64", "2F5E45"
WHITE, SNOW_SHADE, NIGHT = "FFFFFF", "C6D8EE", "1E2748"


def rgb(color):
    return np.array([int(color[i:i + 2], 16) for i in (0, 2, 4)]) / 255


class Picture:
    def __init__(self, width, height):
        self.size = (width, height)
        n = SCALE * SMOOTH
        self.y, self.x = (np.mgrid[0:height * n, 0:width * n] + 0.5) / n
        self.color = np.zeros(self.x.shape + (3,))
        self.alpha = np.zeros(self.x.shape)

    def paint(self, where, color, alpha=1.0):
        """where는 참거짓 또는 0에서 1 사이의 진하기."""
        a = np.asarray(where, float) * alpha
        out = a + self.alpha * (1 - a)
        mixed = rgb(color) * a[..., None] + self.color * (self.alpha * (1 - a))[..., None]
        self.color = mixed / np.maximum(out, 1e-6)[..., None]
        self.alpha = out

    def shadow(self, distance, spread, alpha):
        self.paint(np.clip(1 - distance / spread, 0, 1) ** 2, NIGHT, alpha)

    # 도형 가장자리까지의 거리. 안쪽이 음수다.
    def circle(self, cx, cy, r):
        return np.hypot(self.x - cx, self.y - cy) - r

    def box(self, x0, y0, x1, y1, r):
        dx = np.abs(self.x - (x0 + x1) / 2) - (x1 - x0) / 2 + r
        dy = np.abs(self.y - (y0 + y1) / 2) - (y1 - y0) / 2 + r
        return np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0) - r

    def line(self, x0, y0, x1, y1, r):
        vx, vy = x1 - x0, y1 - y0
        t = np.clip(((self.x - x0) * vx + (self.y - y0) * vy) / (vx * vx + vy * vy), 0, 1)
        return np.hypot(self.x - x0 - t * vx, self.y - y0 - t * vy) - r

    def polygon(self, *points):
        near, inside = np.full(self.x.shape, 1e9), np.zeros(self.x.shape, bool)
        for (x0, y0), (x1, y1) in zip(points, points[1:] + points[:1]):
            near = np.minimum(near, self.line(x0, y0, x1, y1, 0))
            if y0 != y1:
                inside ^= ((y0 > self.y) != (y1 > self.y)) & (self.x < (x1 - x0) * (self.y - y0) / (y1 - y0) + x0)
        return np.where(inside, -near, near)

    def save(self, name):
        h, w = (n // SMOOTH for n in self.alpha.shape)
        shrink = lambda a: a.reshape(h, SMOOTH, w, SMOOTH, -1).mean((1, 3))
        alpha = shrink(self.alpha)
        color = shrink(self.color * self.alpha[..., None]) / np.maximum(alpha, 1e-6)
        pixels = np.round(np.concatenate([color, alpha], 2) * 255).astype(np.uint8)
        rows = b"".join(b"\0" + row.tobytes() for row in pixels)
        chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
        header = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
        OUT.mkdir(parents=True, exist_ok=True)
        (OUT / (name + ".png")).write_bytes(
            b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))


def paper():
    p = Picture(120, 120)
    p.shadow(p.box(12, 16, 108, 112, 28), 9, 0.45)
    body = p.box(8, 6, 112, 108, 30)
    p.paint(body < 0, CREAM_EDGE)
    p.paint(body < -4, CREAM)
    p.paint((body < -12) & (body > -14.5), GOLD, 0.75)
    p.save("Paper")


def row():
    p = Picture(80, 80)
    body = p.box(2, 2, 78, 78, 22)
    p.paint(body < 0, "EFD9AE")
    p.paint(body < -3, "F9E8C6")
    p.save("Row")


def button(name, color, dark):
    p = Picture(110, 110)
    p.shadow(p.box(10, 16, 100, 104, 34), 8, 0.45)
    p.paint(p.box(6, 12, 104, 102, 36) < 0, dark)
    face = p.box(6, 5, 104, 94, 36)
    p.paint(face < 0, color)
    p.paint((face < 0) & (p.box(6, 9, 104, 98, 36) > 0), WHITE, 0.35)
    p.paint((face < -7) & (face > -9.5), WHITE, 0.6)
    p.save(name)


def ribbon():
    p = Picture(300, 90)
    for side in (1, -1):
        at = lambda x: 150 + side * x
        p.paint(p.polygon((at(90), 22), (at(146), 22), (at(130), 52), (at(146), 82), (at(90), 82)) < 0, RED_DARK)
        p.paint(p.polygon((at(112), 72), (at(90), 72), (at(90), 82)) < 0, "6B1F1E")
    body = p.box(38, 6, 262, 73, 8)
    p.paint(body < 0, RED)
    p.paint((np.abs(p.y - 14) < 1.3) & (body < 0), "FFE7B8", 0.9)
    p.paint((np.abs(p.y - 65) < 1.3) & (body < 0), "FFE7B8", 0.9)
    p.save("Ribbon")


def snow():
    """창 오른쪽 위 모서리에 쌓인 눈. 왼쪽에는 뒤집어 쓴다."""
    p = Picture(230, 100)
    lumps = [(32, 39, 9), (55, 36, 14), (86, 34, 19), (120, 30, 23), (156, 28, 25), (190, 33, 24), (207, 48, 16)]
    drips = [(110, 40, 56, 9), (148, 40, 50, 9), (182, 40, 62, 10), (208, 48, 74, 9)]
    def shape(down):
        near = p.box(24, 30 + down, 214, 46 + down, 8)
        for x, y, r in lumps:
            near = np.minimum(near, p.circle(x, y + down, r))
        for x, y0, y1, r in drips:
            near = np.minimum(near, p.line(x, y0 + down, x, y1 + down, r))
        return near
    p.shadow(shape(5), 6, 0.25)
    p.paint(shape(0) < 0, SNOW_SHADE)
    p.paint((shape(0) < 0) & (shape(-6) < 0), WHITE)
    p.save("Snow")


def snowflake(p, cx, cy, size, thick, color, alpha):
    near = np.full(p.x.shape, 1e9)
    for k in range(6):
        ux, uy = np.cos(k * np.pi / 3 + np.pi / 6), np.sin(k * np.pi / 3 + np.pi / 6)
        near = np.minimum(near, p.line(cx, cy, cx + ux * size, cy + uy * size, thick))
        for turn in (np.pi / 4, -np.pi / 4):
            c, s = np.cos(turn), np.sin(turn)
            bx, by = cx + ux * size * 0.58, cy + uy * size * 0.58
            near = np.minimum(near, p.line(bx, by, bx + (ux * c - uy * s) * size * 0.3, by + (ux * s + uy * c) * size * 0.3, thick))
    p.paint(near < 0, color, alpha)


def stick():
    p = Picture(300, 300)
    disc = p.circle(150, 150, 142)
    p.paint(disc < 0, NIGHT, 0.32)
    p.paint((disc < 0) & (disc > -6), WHITE, 0.85)
    snowflake(p, 150, 150, 104, 3.2, WHITE, 0.4)
    p.save("StickBase")

    p = Picture(150, 150)
    p.shadow(p.circle(75, 80, 64), 8, 0.45)
    p.paint(p.circle(75, 77, 67) < 0, "B9C6DC")
    face = p.circle(75, 72, 67)
    p.paint(face < 0, WHITE)
    r, angle = np.hypot(p.x - 75, p.y - 72), np.arctan2(p.y - 72, p.x - 75)
    p.paint((face < -6) & (np.sin(6 * (angle + r * 0.013)) > 0), RED)
    p.paint(p.circle(75, 72, 13) < 0, WHITE)
    p.paint(p.line(45, 40, 60, 31, 5) < 0, WHITE, 0.75)
    p.save("StickCandy")


def bag():
    p = Picture(190, 190)
    p.shadow(p.circle(95, 101, 80), 9, 0.45)
    p.paint(p.circle(95, 99, 84) < 0, "C9A768")
    p.paint(p.circle(95, 91, 84) < 0, CREAM_EDGE)
    face = p.circle(95, 91, 80)
    p.paint(face < 0, CREAM)
    p.paint((face < -6) & (face > -8.5), GOLD, 0.75)
    # 산타 자루
    top = p.polygon((70, 30), (82, 38), (95, 29), (108, 38), (120, 30), (110, 56), (80, 56)) - 3
    p.paint(top < 0, RED)
    sack = np.minimum(p.circle(95, 92, 33), p.box(57, 82, 133, 122, 18))
    sack = np.minimum(sack, p.polygon((82, 54), (108, 54), (128, 92), (62, 92)) - 3)
    p.paint(sack < 0, RED_DARK)
    p.paint((sack < 0) & (p.circle(88, 80, 47) < 0), RED)
    p.paint(p.line(78, 56, 112, 56, 4.5) < 0, GOLD)
    p.paint(p.line(108, 57, 118, 70, 3) < 0, GOLD)
    snowflake(p, 94, 94, 17, 1.8, WHITE, 0.95)
    p.save("BagButton")


def icons():
    p = Picture(60, 60)
    p.paint(np.minimum(p.box(4, 6, 56, 44, 17), p.polygon((14, 38), (30, 40), (14, 55)) - 1.5) < 0, WHITE)
    for x in (18, 30, 42):
        p.paint(p.circle(x, 25, 4) < 0, RED)
    p.save("TalkIcon")

    p = Picture(110, 110)
    p.paint(p.line(24, 88, 74, 38, 7.5) < 0, INK)
    p.paint(p.line(24, 88, 74, 38, 4.5) < 0, "EBC58A")
    head = np.minimum(p.circle(80, 31, 13), p.line(72, 39, 80, 31, 9))
    p.paint(head < 3, INK)
    p.paint(head < 0, RED)
    p.paint(p.circle(76, 27, 3.5) < 0, WHITE, 0.7)
    p.save("MatchIcon")

    p = Picture(80, 80)
    arrow = p.polygon((12, 32), (38, 32), (38, 17), (66, 40), (38, 63), (38, 48), (12, 48))
    p.shadow(arrow - 5, 5, 0.4)
    p.paint(arrow < 7, WHITE)
    p.paint(arrow < 2, "F2B33D")
    p.save("Arrow")


paper()
row()
button("ButtonRed", RED, RED_DARK)
button("ButtonGreen", GREEN, GREEN_DARK)
ribbon()
snow()
stick()
bag()
icons()
