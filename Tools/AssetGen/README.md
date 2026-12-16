# AssetGen — 로컬 GPU로 픽셀 스프라이트 만들기

로컬 ComfyUI(SDXL + 픽셀 LoRA)로 후보를 뽑고, 고른 그림을 게임용 픽셀 아트로 다듬어 Unity 프로젝트에 넣는다.
필요: Python 3 + Pillow, 로컬에서 실행 중인 ComfyUI (http://127.0.0.1:8188).

## 모델 (ComfyUI `models/` 아래에 직접 받아 둔다)
| 파일 | 위치 | 출처 · 라이선스 |
|---|---|---|
| `sd_xl_base_1.0_0.9vae.safetensors` | `checkpoints/` | stabilityai/stable-diffusion-xl-base-1.0 · CreativeML OpenRAIL++-M |
| `pixel-art-xl.safetensors` | `loras/` | nerijs/pixel-art-xl · CreativeML OpenRAIL-M |

## 흐름
1. 후보 생성: `python generate.py specs/dealer.json` → `out/dealer/<변형>_sheet.png` (왼쪽 원본, 오른쪽 게임 크기 4배 확대)
   - 일부만: `--only floor1 --count 4`, 다른 후보: `--seed-offset 100`
   - 후처리 설정만 바꿔 다시 보기: `--resheet` (생성 없이)
2. 고른 번호·후처리 설정·입 위치를 스펙의 `final`에 적는다.
3. 최종 PNG: `python finalize.py specs/dealer.json` → `SlotRogue/Assets/_Project/Art/Dealer/Floor<N>/frame_0~3.png`
4. Unity: 메뉴 **SlotRogue → Setup → All** (VisualCatalog에 연결)

## pixelize.py 단계
8배(또는 `grid`) 격자 축소 → 단색 배경 제거 → 팔레트 축소(`keep` 색은 꼭 남김) → 잡티 제거 →
블록 최빈색으로 목표 크기 축소(`keep` 색 우선) → 잡티 제거 → 1px 외곽선.
배경이 복잡한 후보는 배경 제거가 잘 안 되니 고르지 않는다.

`out/`(후보 이미지)는 저장소에 올리지 않는다.
