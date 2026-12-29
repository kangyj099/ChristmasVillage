"""성냥 장면의 글자를 이루는 불빛 자리를 만들어 Assets/Data/GreetingLights.txt에 저장한다.

둥근 손글씨의 획을 따라 점을 놓는다. 한 줄에 "가로 세로" 하나이고, 빈 줄에서 인사말이 나뉜다.
길이는 소문자 x의 높이를 1로 본 것이고, 인사말마다 가운데가 0이다.

실행: <블렌더 폴더>/5.2/python/bin/python.exe Tools/draw_greeting.py
"""
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parent.parent / "Assets/Data/GreetingLights.txt"
GREETINGS = ["Merry\nChristmas", "Happy\nNew Year"]
SPACING = 0.235    # 불빛 사이 간격
JITTER = 0.022     # 자로 잰 듯하지 않게 흩뜨리는 거리
LETTER_GAP, WORD_GAP = 0.5, 0.8
ROW_GAP = 2.2      # 윗단과 아랫단의 거리
TILT, BOB = 3.5, 0.05  # 글자마다 기울이는 각도와 오르내리는 높이


def line(x0, y0, x1, y1):
    return np.linspace((x0, y0), (x1, y1), 100)


def arc(x, y, wide, tall, start, end):
    """가운데가 (x, y)인 타원의 일부. 각도는 오른쪽이 0이고 반시계로 는다."""
    turn = np.radians(np.linspace(start, end, 100))
    return np.stack([x + wide * np.cos(turn), y + tall * np.sin(turn)], 1)


LETTERS = {
    "M": [line(0, 0, .1, 1.5), line(.1, 1.5, .68, .5), line(.68, .5, 1.26, 1.5), line(1.26, 1.5, 1.36, 0)],
    "C": [arc(.72, .75, .72, .76, 48, 312)],
    "H": [line(0, 1.5, 0, 0), line(1.05, 1.5, 1.05, 0), line(0, .78, 1.05, .78)],
    "N": [line(0, 0, 0, 1.5), line(0, 1.5, 1.08, 0), line(1.08, 0, 1.08, 1.5)],
    "Y": [line(0, 1.5, .55, .72), line(1.1, 1.5, .55, .72), line(.55, .72, .55, 0)],
    "a": [arc(.44, .5, .44, .5, 48, 312), line(1, 1, 1, .22), line(1.04, .06, 1.2, -.02)],
    "e": [line(0, .52, .96, .52), arc(.48, .5, .48, .5, 0, 318)],
    "h": [line(0, 1.5, 0, 0), arc(.4, .58, .4, .42, 170, 0), line(.8, .58, .8, 0)],
    "i": [line(0, .95, 0, 0), line(0, 1.45, 0, 1.45)],
    "m": [line(0, 1, 0, 0), arc(.35, .6, .35, .4, 170, 0), line(.7, .6, .7, 0), arc(1.05, .6, .35, .4, 170, 0), line(1.4, .6, 1.4, 0)],
    "p": [line(0, 1, 0, -.6), arc(.47, .5, .47, .5, 142, -142)],
    "r": [line(0, 1, 0, 0), arc(.42, .52, .42, .48, 160, 50)],
    "s": [arc(.38, .75, .34, .25, 25, 270), arc(.38, .25, .36, .25, 90, -150)],
    "t": [line(.32, 1.42, .32, .3), arc(.58, .3, .26, .3, 180, 300), line(0, .98, .7, .98)],
    "w": [line(0, 1, .32, 0), line(.32, 0, .66, .8), line(.66, .8, 1, 0), line(1, 0, 1.32, 1)],
    "y": [line(0, 1, .44, .1), line(.9, 1, .28, -.6)],
}


def dots(strokes):
    """획마다 양 끝에 하나씩 놓고 사이를 고르게 채운다. 획이 만나는 곳에서는 하나만 남긴다."""
    placed = []
    for stroke in strokes:
        along = np.r_[0, np.hypot(*np.diff(stroke, axis=0).T).cumsum()]
        for at in np.linspace(0, along[-1], max(1, round(along[-1] / SPACING) + 1)):
            dot = np.array([np.interp(at, along, stroke[:, i]) for i in (0, 1)])
            if all(np.hypot(*(dot - other)) > SPACING * 0.62 for other in placed):
                placed.append(dot)
    return np.array(placed)


random = np.random.default_rng(24)


def write(row):
    """한 단을 쓰고 가로로 가운데를 맞춘다."""
    x, letters = 0, []
    for letter in row:
        if letter == " ":
            x += WORD_GAP
            continue
        shape = dots(LETTERS[letter])
        width = shape[:, 0].max()
        turn = np.radians(random.uniform(-TILT, TILT))
        middle = (width / 2, 0.5)
        shape = (shape - middle) @ np.array([[np.cos(turn), np.sin(turn)], [-np.sin(turn), np.cos(turn)]]) + middle
        letters.append(shape + (x, random.uniform(-BOB, BOB)))
        x += width + LETTER_GAP
    return np.concatenate(letters) - ((x - LETTER_GAP) / 2, 0)


blocks = []
for greeting in GREETINGS:
    lights = np.concatenate([write(row) - (0, i * ROW_GAP) for i, row in enumerate(greeting.split("\n"))])
    lights += random.uniform(-JITTER, JITTER, lights.shape)
    lights -= (lights.min(0) + lights.max(0)) / 2
    print(f"{greeting!r}: 불빛 {len(lights)}개, 크기 {np.ptp(lights, 0).round(2)}")
    blocks.append("\n".join(f"{x:.3f} {y:.3f}" for x, y in lights))
OUT.write_text("\n\n".join(blocks) + "\n", encoding="utf-8", newline="\n")
