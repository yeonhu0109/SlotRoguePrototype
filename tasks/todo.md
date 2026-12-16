# 프로토타입 v0 (Unity C#) 계획

## 목표
기획서(`code_artifact.md`)의 핵심 루프(스핀 → 페이라인 정산 → 누적 핸드 → AP 액션 → 적 턴)를
**씬 세팅 없이 Play 버튼만 누르면 돌아가는** 최소 프로토타입으로 검증한다.

## 구조
- `Assets/Scripts/Core/` — 순수 C# 로직 (UnityEngine 참조 없음, asmdef `noEngineReferences`)
  - `Symbols.cs` — 심볼 enum, 카드 정의 DB(8종 × 기본/강화)
  - `SlotMachine.cs` — 심볼 풀(=덱), 3×3 그리드, 홀드/리롤
  - `PaylineEvaluator.cs` — 가로 3라인 판정
  - `Battle.cs` — 전투 상태/턴 흐름/카드 효과/적 의도
  - `Run.cs` — 3연전 런, 보상(심볼 추가/제거)
- `Assets/Scripts/View/PrototypeGame.cs` — IMGUI(OnGUI) 화면. `RuntimeInitializeOnLoadMethod`로 자동 생성
- `Assets/Tests/EditMode/` — 로직 단위 테스트

## 프로토타입용 규칙 결정 (기획서 모호점 → 임시 기본값)
- 2매치: 라인 3칸 중 아무 2칸이 같으면 인정 (인접 여부 무관)
- 스핀: 턴당 1회 기본 스핀 → (칩 2개 또는 토큰 1개로 전체 리롤) → [정산]에서 한 번만 카드 지급
- 홀드 기능 없음 (2026-12-15 사용자 결정으로 제거)
- 릴 = 공용 심볼 풀(가중 랜덤). 시작 풀은 4종으로 압축해 매치율 확보
- 핸드 상한 8, 초과분은 장당 칩 +1로 환전
- 잭팟: 다중 라인/3매치로 게이지 충전, 가득 차면 손패의 기본 카드 전부 강화(+)
- 조커 복제는 조커 카드를 대상으로 할 수 없음 (무한 루프 방지)
- '드로우' = 심볼 풀에서 무작위 기본 카드 1장 획득

## 체크리스트
- [x] Unity 프로젝트 생성 (6000.0.63f1 LTS) — `SlotRoguePrototype/`
- [x] Core 로직 작성
- [x] IMGUI 뷰 + 자동 부트스트랩
- [x] EditMode 테스트 작성
- [x] 배치모드로 컴파일 확인 + 테스트 실행
- [x] 결과 정리

## 결과 (2026-12-15)
- EditMode 테스트 17/17 통과 (페이라인, 정산/칩/게이지, 리롤·홀드, 핸드 오버플로우, 잭팟, 조커 복제 제한,
  배율, 도박 성공/실패, 방어·반격, 약화·무력화, 소각·판돈, 자해 사망, 런 보상/클리어)
- Windows 빌드 성공, 실행 화면에서 한글 렌더링·스핀/정산/카드 사용 동작 확인, Player.log 예외 없음
- 추가: `Assets/Editor/PrototypeSetup.cs` (메뉴 SlotRogue/Create Main Scene, 배치 빌드 메서드)
- 적용된 임시 규칙: 리롤 칩 2, 잭팟 게이지 4, 보상 시 심볼 ×2 추가 또는 1개 제거, 층 이동 시 HP +10

# 비주얼 v1 계획 (3D 테이블 + 2D UI, 코드 생성 아트)

## 1단계: 기반 (메인 에이전트)
- [x] Core: `BattleEvent` 이벤트 스트림 추가 (애니메이션 트리거용) + 테스트 (18/18 통과)
- [x] 패키지: com.unity.ugui 추가, Linear 색 공간
- [x] `View/Foundation/`: GameController(요청 API·이벤트 중계·입력 잠금), Sequencer(애니메이션 직렬 큐),
      SceneRig(카메라·캔버스·레이어·앵커), Theme(색·폰트·안전한 머티리얼), ProceduralArt(심볼 아이콘 8종 등),
      UIFactory, Tween, AutoPilot(-autopilot -shotDir 자동 플레이·스크린샷)
- [x] 모듈 스텁 4개 (동작하는 최소 버전): Slot / Hand / Table / Hud — 기존 IMGUI 화면 대체
- [x] 빌드 + 오토파일럿 스크린샷으로 통합 동작 확인
- 교훈: 빌드에서 Standard 셰이더가 빠져 마젠타 → Resources/Materials/LitBase.mat로 포함시킴.
  PostMessage 가짜 클릭은 uGUI에 안 먹힘 → AutoPilot으로 검증

## 2단계: 분업 (서브 에이전트 3개, worktree 격리)
- ① 슬롯: `View/Slot/` — 3D 슬롯 머신, 릴 회전·감속 연출, 당첨 라인 하이라이트, 스핀/리롤/정산 컨트롤
- ② 손패: `View/Hand/` — 부채꼴 카드, 호버·사용 연출, 조커 대상 선택, 획득/소각 연출, 턴 종료
- ③ 테이블·HUD: `View/Table/`, `View/Hud/` — 방/테이블/조명/딜러, HP·AP·칩·잭팟 HUD, 의도 표시,
      피해 숫자·화면 흔들림, 보상/종료 화면
- 규칙: 자기 폴더만 수정, Foundation·Core 수정 금지(필요하면 보고), 각자 worktree에서 배치 컴파일 확인

## 3단계: 통합 (메인 에이전트)
- [x] Unity 6000.5.7f1로 업그레이드 확정 (사용자 결정)
- [x] 브랜치 3개 병합 (충돌 없음), 손패 카드 출발점을 SlotMachineView.CardExitLocal로 연결
- [x] 6000.5.7f1에서 테스트 18/18, 빌드 성공, 오토파일럿 44장 — 로그 예외 0
- 남은 문제: 딜러가 슬롯 캐비닛에 가려 머리만 보임 (카메라/딜러/캐비닛 배치 조정 필요),
  승리·패배 화면과 도박 불발 연출은 오토파일럿으로 미확인

## 슬롯 머신 테이블 왼쪽 이동
- [x] SceneRig.SlotAnchor (0,0,0.1) → (-1.6,0,0.5), y축 -20° (정면이 플레이어 쪽)
- [x] 자리 겹치는 테이블 소품 정리: 플레이어 칩 링 (-1.7,0.7) → 중앙 앞 (0,0.35), 리볼버·총알 → 테이블 오른쪽 앞
- [x] 손패 배출구·슬롯 FX는 SlotAnchor.TransformPoint 기반이라 자동으로 따라감
- [x] 빌드 성공, 테스트 18/18, 오토파일럿 샷 — 딜러 전신 보임, 로그 예외 0
- 남은 점: 딜러 왼팔이 슬롯 레버 뒤로 일부 가려짐, 캐비닛 왼쪽 아래 모서리가 플레이어 HUD에 살짝 걸침

## 당첨 표시 + 정산 미리보기
문제: 스핀 직후엔 아무 표시가 없고 정산을 눌러야 당첨 라인이 보임. 무슨 카드를 받을지도 미리 알 수 없음.
- [x] Core: `Battle.PreviewCollect()` → `CollectPreview`(당첨 라인, 받을 카드, 손패 초과 수, 보너스 칩, 게이지 증가, 잭팟 여부).
      `Collect()`도 같은 계산을 쓰도록 정리해 미리보기와 실제 결과가 어긋날 수 없게 함
- [x] 테스트: 미리보기 == 실제 정산 결과 (카드·칩·게이지·잭팟·손패 초과), 꽝 미리보기 → 20/20 통과
- [x] 슬롯: 스핀/리롤 릴이 멈추면 바로 당첨 칸 테두리 + 라인 + 행 램프 + 비당첨 칸 어둡게 (정산 때는 기존 팝 연출)
- [x] 미리보기 패널 (SlotRewardPreview): 슬롯 버튼 패널 아래에 미니 카드(아이콘·이름·AP·효과),
      테두리 색 = 해당 라인 하이라이트 색, 초과 카드는 "손패 가득 → 칩 +1", 하단에 보너스 칩·잭팟 게이지. 꽝이면 안내 문구
- [x] 빌드 성공, 오토파일럿 24장 로그 예외 0 — 스핀 직후 하이라이트·미리보기, 정산 후 숨김 확인
- 발견: 첫 오토파일럿이 정산 중 멈춤 → 창 포커스를 잃으면 일시정지(runInBackground 0)가 원인으로 보임.
  오토파일럿 모드에서만 runInBackground = true로 바꾼 뒤 정상 완주
- 미확인: 꽝/손패 초과/잭팟 미리보기 화면은 오토파일럿에서 안 나와 스크린샷으로는 못 봄 (로직은 테스트로 검증)

## 다음 후보
- 밸런스 플레이테스트 (카드 수급량 vs AP 3, 적 체력)
- 대각선 페이라인 해금, 유물, 상점
- 데이터(카드/적)를 ScriptableObject로 이전, IMGUI → uGUI/UI Toolkit + 릴 회전 연출

## 2D 픽셀 화면 전환 (에셋 적용)
- [x] 1단계 기반: 픽셀 스케일 6, ArtLibrary(로컬 전용 에셋 크롭), PixelCanvas, Galmuri 폰트 (909178c)
- [x] 2단계 분업: 테이블·딜러 / 슬롯 캐비닛·릴 / 손패·HUD 픽셀화 (서브 에이전트 3개, 충돌 없이 병합)
- [x] 통합: 딜러 머리가 HUD·의도 아이콘에 가려 딜러를 내리고 의도 아이콘을 머리 오른쪽으로 (45f1f2a)
- 결과: 사용자가 방향 전환 → 아래 "3D 방 + 2D 딜러 + 상점"으로 이어짐

## 저해상도 픽셀 3D 방 + 2D 딜러 + 전투 사이 1인칭 상점
사용자 결정: 1인칭 자유 이동(WASD+마우스, E) / 화폐는 기존 칩 / 상품은 유물 + 심볼 추가·강화·제거 / 저해상도 픽셀 3D
- [x] 1단계 Core: RunPhase.Reward → Shop, 승리 칩 8+4×층, 상점(유물 3·심볼 추가 2·강화 1·제거 1),
      유물 6종(행운의 동전·탄약 벨트·강철 조끼·단골 손님·잭팟 램프·핏빛 반지), 심볼 강화(2매치도 강화 카드)
- [x] 1단계 테스트: 상점 구매/칩 부족/중복 구매/보유 유물 제외, 유물 효과 6종, 심볼 강화 → 29/29 통과
- [x] 1단계 기반: 3D 카메라 → 320×180 RenderTexture → WorldView(RawImage), SceneRig.Follow(UI 지점을 3D에 붙임),
      ScreenRay(화면 → 3D 광선), Materials.PixelLit, GameController.RequestBuy/RequestLeaveShop/ItemBought,
      오토파일럿 상점 처리(하나 사고 떠나기), 보상 오버레이 제거
- [x] 2단계 분업: Table(3D 방·테이블 복원 + 2D 딜러 빌보드) / Slot(3D 캐비닛 복원 + 픽셀 심볼) / Shop(1인칭 이동·상점 공간·구매 UI)
- [x] 3단계 통합: 병합(충돌 없음), 2D 영역 제거, 테스트 29/29, 빌드 성공, 오토파일럿 140장 로그 예외 0
      — 1층 승리 → 상점 구매 → 2층 전투 정상 표시 확인 (사용자 제보 '상점 후 어두운 화면'은 합친 빌드에서 재현 안 됨)

# 본 프로젝트 SlotRogue — 씬·프리팹 전환 (전투+상점 이식)

계획: 프로토타입(런타임 코드 생성)을 `Prototype/`로 옮기고, 새 `SlotRogue/` 프로젝트에서 씬·프리팹 에셋으로 다시 만든다.
결정: URP / 새 Input System / 그레이박스 + 교체 쉬운 프리팹(루트=동작, `Visual`=모델, 이름 있는 Anchor) / 외부 에셋·Galmuri 로컬 전용 계속 사용.

- [x] 저장소 정리: `SlotRoguePrototype/` → `Prototype/SlotRoguePrototype/`, .gitignore·CREDITS 경로 갱신
- [x] 기반: 패키지, Core·테스트 복사, Foundation(GameManager·GameModule·Stage·CameraRig·GameInput·VisualCatalog·Sequencer·AutoPilot), 입력 액션 에셋
- [x] 에디터 도구: ProjectSetup(URP·TMP 픽셀 폰트·RenderTexture·아이콘 굽기·외부 스프라이트 분할·카탈로그·Casino 씬), PixelArtImporter, BuildTools(빌드·Play 없는 씬 촬영), CasinoAssembler
- [x] 분업(서브 에이전트 4): Table(방·테이블·2D 딜러) / Slot(3D 머신·패널) / Hand+Hud(카드·HUD·오버레이) / Shop(상점 공간·1인칭·구매 UI)
- [x] 통합: 병합 → CasinoAssembler로 Casino.unity에 설치, PlayMode 스모크 테스트 추가

## 리뷰
- EditMode 29/29, PlayMode 스모크(전투 → 상점 → 2층 전투, 에러 로그 0) 통과
- Play 없이 Casino 씬 촬영: 방·테이블·딜러·슬롯 머신이 실제 오브젝트로 보임
- 빌드 + 오토파일럿 80장: 1층 승리 → 상점 구매 → 2층 전투 정상 표시, 플레이어 로그 Exception 0
- 한계: 1인칭 걷기·레버 클릭은 사람이 직접 확인 필요. 잭팟·꽝 글자 연출, 딜러 쓰러짐은 스크린샷으로 못 봄.
  TMP 동적 폰트 에셋이 플레이 중 글리프를 추가해 로컬에서 바뀔 수 있음. 프리팹 빌더를 다시 돌리면 손으로 고친 프리팹이 덮어써짐.
  "상점 후 어두운 화면"은 원인 후보(카메라·레이어 알파·커서)를 모두 복구하도록 했지만 원래 버그는 재현하지 못함.

# 로컬 GPU(RTX 5070)로 2D 픽셀 스프라이트 — 첫 대상: 층별 딜러

- [x] ComfyUI 포터블(CUDA 13, 저장소 밖) + SDXL base 1.0(0.9 VAE) + pixel-art-xl LoRA, 라이선스 확인(OpenRAIL 계열)
- [x] `Tools/AssetGen`: generate.py(ComfyUI API → 후보 + 비교 이미지), pixelize.py, finalize.py, 스펙·워크플로
- [x] 층별 후보 8장씩 → 사용자 선택(추천대로 1층 #5 / 2층 #6 / 3층 #3) → 48×64 픽셀 프레임 + 말하기 프레임 3장
- [x] Unity: VisualCatalog 층 전용 프레임, TableDealer가 층 프레임 사용, 임포터가 딜러 월드 높이 유지, 카탈로그 자동 연결

## 리뷰
- 평균 축소는 흐려서 블록 최빈색 축소 + 잡티 제거로 바꿈. 3층 붉은 눈은 `keep` 색(팔레트·축소 우선)으로 보존.
- 말하기 프레임은 inpaint 대신 입 픽셀만 바꾸는 방식 (이 크기에서 inpaint는 다른 픽셀까지 흔들림).
- EditMode 29/29, PlayMode 스모크 통과, 빌드 + 오토파일럿 170장: 1·2·3층 딜러가 각각 다르게 표시, 예외 0.
- 한계: 에디터(Play 전) 화면의 딜러 프리팹은 아직 기존 대체 그림. 3층 딜러는 어두운 조명에서 꽤 어둡게 보임.
