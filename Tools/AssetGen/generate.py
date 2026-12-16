"""스펙 파일대로 로컬 ComfyUI에 이미지 생성을 요청하고, 후보 비교 이미지(contact sheet)를 만든다.

  python generate.py specs/dealer.json                 # 모든 변형, 스펙의 count장씩
  python generate.py specs/dealer.json --only floor1 --count 4 --seed-offset 100

결과: out/<스펙 이름>/<변형>/NN.png (원본), NN_px.png (픽셀 후처리 미리보기), out/<스펙 이름>/<변형>_sheet.png
ComfyUI가 먼저 떠 있어야 한다 (기본 http://127.0.0.1:8188).
"""
from __future__ import annotations

import argparse
import copy
import io
import json
import time
import urllib.parse
import urllib.request
import uuid
from pathlib import Path

from PIL import Image, ImageDraw

from pixelize import pixelize

HERE = Path(__file__).resolve().parent


def fill(node, values):
    """워크플로 안의 "$키" 문자열을 값으로 바꾼다 (숫자 타입 유지)."""
    if isinstance(node, dict):
        return {k: fill(v, values) for k, v in node.items()}
    if isinstance(node, list):
        return [fill(v, values) for v in node]
    if isinstance(node, str) and node.startswith("$"):
        key = node[1:]
        if key not in values:
            raise KeyError(f"스펙에 '{key}' 값이 없음")
        return values[key]
    return node


def request(url, path, data=None):
    req = urllib.request.Request(url + path, data=json.dumps(data).encode() if data is not None else None,
                                 headers={"Content-Type": "application/json"} if data is not None else {})
    with urllib.request.urlopen(req, timeout=60) as r:
        return r.read()


def run(url, workflow, timeout=600):
    """워크플로를 큐에 넣고 끝날 때까지 기다린 뒤 첫 이미지(PIL)를 돌려준다."""
    resp = json.loads(request(url, "/prompt", {"prompt": workflow, "client_id": str(uuid.uuid4())}))
    pid = resp["prompt_id"]
    start = time.time()
    while time.time() - start < timeout:
        hist = json.loads(request(url, f"/history/{pid}"))
        if pid in hist:
            entry = hist[pid]
            status = entry.get("status", {})
            if status.get("status_str") == "error":
                raise RuntimeError(f"ComfyUI 오류: {json.dumps(status)[:500]}")
            for out in entry.get("outputs", {}).values():
                for im in out.get("images", []):
                    q = urllib.parse.urlencode({"filename": im["filename"], "subfolder": im["subfolder"], "type": im["type"]})
                    return Image.open(io.BytesIO(request(url, f"/view?{q}")))
        time.sleep(0.5)
    raise TimeoutError(f"{timeout}초 안에 끝나지 않음: {pid}")


def contact_sheet(items, title, scale=4, cols=4):
    """(번호, 원본, 픽셀) 목록 → 한 장. 원본은 축소, 픽셀은 scale배 확대해 나란히."""
    raw_h = 256
    cells = []
    for n, raw, px in items:
        r = raw.resize((round(raw.width * raw_h / raw.height), raw_h), Image.LANCZOS)
        p = px.resize((px.width * scale, px.height * scale), Image.NEAREST)
        cw, ch = r.width + p.width + 24, max(r.height, p.height) + 28
        cell = Image.new("RGB", (cw, ch), (32, 28, 34))
        cell.paste(r, (8, 24))
        bg = Image.new("RGBA", p.size, (60, 52, 60, 255))
        bg.alpha_composite(p)
        cell.paste(bg.convert("RGB"), (r.width + 16, 24 + (r.height - p.height)))
        ImageDraw.Draw(cell).text((8, 6), f"#{n}", fill=(255, 220, 120))
        cells.append(cell)
    cw = max(c.width for c in cells)
    ch = max(c.height for c in cells)
    rows = (len(cells) + cols - 1) // cols
    sheet = Image.new("RGB", (cw * min(cols, len(cells)), ch * rows + 24), (20, 18, 22))
    ImageDraw.Draw(sheet).text((8, 6), title, fill=(230, 230, 230))
    for i, c in enumerate(cells):
        sheet.paste(c, ((i % cols) * cw, 24 + (i // cols) * ch))
    return sheet


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("spec")
    ap.add_argument("--url", default="http://127.0.0.1:8188")
    ap.add_argument("--only", nargs="*", help="이 변형만 생성")
    ap.add_argument("--count", type=int, help="변형마다 몇 장 (기본: 스펙의 count)")
    ap.add_argument("--seed-offset", type=int, default=0, help="같은 프롬프트로 다른 후보를 뽑을 때")
    ap.add_argument("--resheet", action="store_true", help="새로 생성하지 않고 기존 원본으로 픽셀 미리보기·비교 이미지만 다시 만든다")
    a = ap.parse_args()

    spec_path = Path(a.spec)
    if not spec_path.is_absolute():
        spec_path = (Path.cwd() / spec_path) if spec_path.exists() else HERE / spec_path
    spec = json.loads(spec_path.read_text(encoding="utf-8"))
    workflow = json.loads((HERE / "workflows" / spec["workflow"]).read_text(encoding="utf-8"))
    count = a.count or spec.get("count", 4)
    px_cfg = spec.get("pixelize")
    out_root = HERE / "out" / spec["name"]

    for key, var in spec["variants"].items():
        if a.only and key not in a.only:
            continue
        out_dir = out_root / key
        out_dir.mkdir(parents=True, exist_ok=True)
        items = []
        for i in range(count):
            n = a.seed_offset + i
            values = dict(spec["params"])
            values.update({k: v for k, v in var.items() if k not in ("label",)})
            values["seed"] = var["seed"] + n
            values["prefix"] = f"{spec['name']}_{key}"
            t = time.time()
            raw_path = out_dir / f"{n:02d}.png"
            if a.resheet:
                if not raw_path.exists():
                    continue
                raw = Image.open(raw_path)
            else:
                raw = run(a.url, fill(copy.deepcopy(workflow), values))
                raw.save(raw_path)
            px = pixelize(raw, **px_cfg) if px_cfg else raw
            px.save(out_dir / f"{n:02d}_px.png")
            items.append((n, raw.convert("RGB"), px.convert("RGBA")))
            print(f"{key} #{n} seed={values['seed']} {time.time() - t:.1f}s", flush=True)
        sheet = contact_sheet(items, f"{spec['name']} / {key}")  # 기본 폰트는 한글 불가 → 키만
        sheet_path = out_root / f"{key}_sheet.png"
        sheet.save(sheet_path)
        print(f"sheet: {sheet_path}", flush=True)


if __name__ == "__main__":
    main()
