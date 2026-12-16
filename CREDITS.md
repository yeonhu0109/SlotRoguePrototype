# 크레딧

## 저장소에 포함된 에셋
- **Galmuri11** 픽셀 폰트 — Lee Minseo (quiple), [SIL Open Font License 1.1](SlotRogue/Assets/_Project/Fonts/Galmuri-OFL.txt)
  https://github.com/quiple/galmuri

## 로컬 GPU로 생성한 에셋 (저장소에 포함)
- 딜러 3종 (`SlotRogue/Assets/_Project/Art/Dealer/`) — 로컬 ComfyUI로 생성 후 `Tools/AssetGen`으로 픽셀 후처리·말하기 프레임 제작.
  모델: Stable Diffusion XL base 1.0 (Stability AI, CreativeML OpenRAIL++-M) + Pixel Art XL LoRA (nerijs, CreativeML OpenRAIL-M).

## 로컬에서만 쓰는 에셋 (재배포 금지라 저장소에 없음)
- 본 프로젝트: `SlotRogue/Assets/_Project/ThirdParty/`에 받은 폴더째 넣고 Unity 메뉴 **SlotRogue → Setup → All**
  (스프라이트 분할·VisualCatalog 연결, 배치 빌드는 자동 실행). 없으면 직접 만든 대체 아이콘이 쓰인다.
- 프로토타입: `Prototype/SlotRoguePrototype/Assets/Art/`에 넣고 메뉴 **SlotRogue → Build Art Library**.

| 에셋 | 제작 | 받는 곳 | 쓰는 곳 |
|---|---|---|---|
| Survival Horror Weapons Pack 16x16 | Danilo Mattos (@zani.pixels) | https://zanipixels.itch.io/survival-horror | 리볼버·피 묻은 칼 심볼 |
| Casino Night (Poker FREE Files) | chasersgaming | https://chasersgaming.itch.io/asset-pack-casino-night-sms | 딜러(직접 만든 딜러가 없을 때 대체)·칩·조커 카드 |
