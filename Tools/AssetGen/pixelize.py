"""생성 이미지 → 게임용 픽셀 스프라이트 PNG.

단계: 8배 격자 축소(pixel-art-xl 출력) → 단색 배경 제거(가장자리에서 flood-fill) → 내용 영역 자르기
     → 팔레트 축소 → 잡티 제거 → 블록 최빈색으로 목표 크기 축소(아래 가운데 정렬) → 잡티 제거 → 선택적 1px 외곽선.
평균 축소는 흐려지고, 최빈색 축소는 원래 색 경계를 유지한다.

명령줄:  python pixelize.py 입력.png 출력.png --width 40 --height 52 --colors 16 [--outline]
"""
from __future__ import annotations

import argparse
from collections import Counter, deque

from PIL import Image

OUTLINE = (18, 10, 14, 255)


def _dist2(a, b):
    return (a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2


def remove_background(img: Image.Image, tolerance: int = 40) -> Image.Image:
    """가장자리와 이어진, 배경색(모서리 색의 중앙값)과 비슷한 픽셀을 투명으로."""
    img = img.convert("RGB")
    w, h = img.size
    px = img.load()
    corners = [px[0, 0], px[w - 1, 0], px[0, h - 1], px[w - 1, h - 1]]
    bg = tuple(sorted(c[i] for c in corners)[1] for i in range(3))
    tol2 = tolerance * tolerance

    seen = bytearray(w * h)
    q = deque()
    for x in range(w):
        q.append((x, 0)); q.append((x, h - 1))
    for y in range(h):
        q.append((0, y)); q.append((w - 1, y))
    while q:
        x, y = q.popleft()
        i = y * w + x
        if seen[i] or _dist2(px[x, y], bg) > tol2:
            continue
        seen[i] = 1
        if x > 0: q.append((x - 1, y))
        if x < w - 1: q.append((x + 1, y))
        if y > 0: q.append((x, y - 1))
        if y < h - 1: q.append((x, y + 1))

    out = img.convert("RGBA")
    op = out.load()
    for y in range(h):
        for x in range(w):
            if seen[y * w + x]:
                op[x, y] = (0, 0, 0, 0)
    return out


def fit(img: Image.Image, width: int, height: int) -> Image.Image:
    """내용 영역을 잘라 목표 캔버스에 맞춘다 (비율 유지, 아래 가운데). 색은 BOX 평균, 알파는 반 이상이면 불투명."""
    box = img.getbbox()
    if box is None:
        return Image.new("RGBA", (width, height))
    img = img.crop(box)
    scale = min(width / img.width, height / img.height)
    size = (max(1, round(img.width * scale)), max(1, round(img.height * scale)))
    alpha = img.getchannel("A").resize(size, Image.BOX).point(lambda a: 255 if a >= 128 else 0)
    # 투명 픽셀 색이 섞여 테두리가 어두워지지 않게: 알파 가중 평균
    rgba = img.copy()
    premult = Image.new("RGBA", img.size)
    premult.paste(rgba, mask=rgba.getchannel("A"))
    rgb = premult.convert("RGB").resize(size, Image.BOX)
    a_avg = img.getchannel("A").resize(size, Image.BOX)
    rp, ap = rgb.load(), a_avg.load()
    for y in range(size[1]):
        for x in range(size[0]):
            a = ap[x, y]
            if a:
                r, g, b = rp[x, y]
                rp[x, y] = (min(255, r * 255 // a), min(255, g * 255 // a), min(255, b * 255 // a))
    small = rgb.convert("RGBA")
    small.putalpha(alpha)
    canvas = Image.new("RGBA", (width, height))
    canvas.paste(small, ((width - size[0]) // 2, height - size[1]))
    return canvas


def reduce_palette(img: Image.Image, colors: int, keep=()) -> Image.Image:
    """불투명 픽셀만으로 팔레트를 만들어 색 수를 줄인다. keep의 색(작지만 중요한 색, 예: 붉은 눈)은 팔레트에 꼭 넣는다."""
    alpha = img.getchannel("A")
    rgb = img.convert("RGB")
    opaque = [p for p, a in zip(rgb.getdata(), alpha.getdata()) if a]
    if not opaque:
        return img
    sample = Image.new("RGB", (len(opaque), 1))
    sample.putdata(opaque)
    pal = sample.quantize(colors=max(2, colors - len(keep)), method=Image.Quantize.MEDIANCUT)
    if keep:
        entries = pal.getpalette()[: 3 * max(2, colors - len(keep))]
        for c in keep:
            entries += list(c)
        pal = Image.new("P", (1, 1))
        pal.putpalette(entries + [0] * (768 - len(entries)))
    out = rgb.quantize(palette=pal, dither=Image.Dither.NONE).convert("RGBA")
    out.putalpha(alpha)
    return out


def add_outline(img: Image.Image, color=OUTLINE) -> Image.Image:
    """불투명 영역 바깥 4방향 이웃에 1px 외곽선."""
    w, h = img.size
    src = img.load()
    out = img.copy()
    op = out.load()
    for y in range(h):
        for x in range(w):
            if src[x, y][3]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and src[nx, ny][3]:
                    op[x, y] = color
                    break
    return out


def despeckle(img: Image.Image, passes: int = 1) -> Image.Image:
    """외톨이 픽셀(4방향 이웃 중 같은 색 없음) 중 이웃 3개 이상이 같은 색이면 그 색으로 — 생성 이미지의 잡티 제거."""
    for _ in range(passes):
        w, h = img.size
        src = img.load()
        out = img.copy()
        op = out.load()
        for y in range(h):
            for x in range(w):
                c = src[x, y]
                if not c[3]:
                    continue
                nb = [src[x + dx, y + dy] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))
                      if 0 <= x + dx < w and 0 <= y + dy < h]
                if c in nb:
                    continue
                best, n = Counter(nb).most_common(1)[0]
                if n >= 3 and best[3]:
                    op[x, y] = best
        img = out
    return img


def mode_fit(img: Image.Image, width: int, height: int, priority=frozenset()) -> Image.Image:
    """내용 영역을 잘라 블록마다 가장 많은 색으로 축소 (비율 유지, 아래 가운데). 블록의 반 이상이 투명이면 투명.
    priority 색(RGBA)이 블록에 하나라도 있으면 그 색을 쓴다 — 눈처럼 작지만 중요한 점이 사라지지 않게."""
    box = img.getbbox()
    if box is None:
        return Image.new("RGBA", (width, height))
    img = img.crop(box)
    scale = min(width / img.width, height / img.height, 1.0)
    sw, sh = max(1, round(img.width * scale)), max(1, round(img.height * scale))
    src = img.load()
    small = Image.new("RGBA", (sw, sh))
    sp = small.load()
    for y in range(sh):
        y0 = int(y / scale); y1 = min(img.height, max(y0 + 1, int((y + 1) / scale)))
        for x in range(sw):
            x0 = int(x / scale); x1 = min(img.width, max(x0 + 1, int((x + 1) / scale)))
            c = Counter(src[i, j] for j in range(y0, y1) for i in range(x0, x1))
            opaque = [(k, v) for k, v in c.items() if k[3]]
            if sum(v for _, v in opaque) * 2 < sum(c.values()):
                continue
            hit = [k for k, _ in opaque if k in priority]
            sp[x, y] = hit[0] if hit else max(opaque, key=lambda kv: kv[1])[0]
    canvas = Image.new("RGBA", (width, height))
    canvas.paste(small, ((width - sw) // 2, height - sh))
    return canvas


def pixelize(img: Image.Image, width: int, height: int, colors: int = 16, outline: bool = False,
             grid: int = 8, tolerance: int = 40, keep=()) -> Image.Image:
    if grid > 1:
        img = img.convert("RGB").resize((img.width // grid, img.height // grid), Image.BOX)
    img = remove_background(img, tolerance)
    img = reduce_palette(img, colors, [tuple(c) for c in keep])
    img = despeckle(img)
    # 외곽선 1px 자리를 남기고 맞춘다
    pad = 1 if outline else 0
    img = mode_fit(img, width - pad * 2, height - pad, frozenset(tuple(c) + (255,) for c in keep))
    img = despeckle(img)
    if outline:
        canvas = Image.new("RGBA", (width, height))
        canvas.paste(img, (pad, 0))
        img = add_outline(canvas)
    return img


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("src")
    ap.add_argument("dst")
    ap.add_argument("--width", type=int, required=True)
    ap.add_argument("--height", type=int, required=True)
    ap.add_argument("--colors", type=int, default=16)
    ap.add_argument("--outline", action="store_true")
    ap.add_argument("--grid", type=int, default=8, help="생성 이미지의 픽셀 격자 크기 (pixel-art-xl = 8)")
    ap.add_argument("--tolerance", type=int, default=40, help="배경색 허용 거리")
    ap.add_argument("--keep", nargs="*", default=[], help="팔레트에 꼭 남길 색 (예: ff2020)")
    a = ap.parse_args()
    keep = [tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) for h in a.keep]
    out = pixelize(Image.open(a.src), a.width, a.height, a.colors, a.outline, a.grid, a.tolerance, keep)
    out.save(a.dst)
    print(f"{a.dst} {out.size}")


if __name__ == "__main__":
    main()
