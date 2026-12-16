"""스펙의 "final"에 적힌 선택(후보 번호·후처리 설정·입 위치)으로 게임용 프레임 PNG를 만든다.

  python finalize.py specs/dealer.json

프레임: frame_0 = 입 다문 기본, frame_1~3 = 말하기 (입 픽셀만 바꿔 일관성 유지).
결과는 저장소의 Unity 프로젝트 안(스펙의 dest)에 쓰인다 → ProjectSetup.SetupAll이 VisualCatalog에 연결.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

from PIL import Image

from pixelize import pixelize

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
MOUTH = (40, 12, 16, 255)   # 벌린 입 (어두운 선)
INNER = (92, 24, 28, 255)   # 입 안


def talk_frames(base: Image.Image, y: int, x0: int, x1: int):
    """입 다문 기본 → [기본, 살짝, 크게, 살짝(가운데만 깊게)]."""
    frames = [base.copy()]
    a = base.copy(); p = a.load()
    for x in range(x0 + 1, x1):
        p[x, y] = MOUTH
    frames.append(a)
    b = base.copy(); p = b.load()
    for x in range(x0, x1 + 1):
        p[x, y] = MOUTH
    for x in range(x0 + 1, x1):
        p[x, y + 1] = INNER
    frames.append(b)
    c = base.copy(); p = c.load()
    for x in range(x0 + 1, x1):
        p[x, y] = MOUTH
    p[(x0 + x1) // 2, y + 1] = INNER
    frames.append(c)
    return frames


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("spec")
    a = ap.parse_args()
    spec_path = Path(a.spec)
    if not spec_path.exists():
        spec_path = HERE / spec_path
    spec = json.loads(spec_path.read_text(encoding="utf-8"))
    final = spec["final"]
    for key, sel in final["picks"].items():
        raw = Image.open(HERE / "out" / spec["name"] / key / f"{sel['pick']:02d}.png")
        cfg = dict(sel["pixelize"])
        cfg["keep"] = [tuple(c) for c in cfg.get("keep", [])]
        base = pixelize(raw, **cfg)
        dest = REPO / final["dest"].format(floor=sel["floor"])
        dest.mkdir(parents=True, exist_ok=True)
        for i, f in enumerate(talk_frames(base, *sel["mouth"])):
            f.save(dest / f"frame_{i}.png")
        print(f"{key}: #{sel['pick']} -> {dest.relative_to(REPO)}")


if __name__ == "__main__":
    main()
