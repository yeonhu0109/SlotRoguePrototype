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

## 다음 후보
- 밸런스 플레이테스트 (카드 수급량 vs AP 3, 적 체력)
- 대각선 페이라인 해금, 유물, 상점
- 데이터(카드/적)를 ScriptableObject로 이전, IMGUI → uGUI/UI Toolkit + 릴 회전 연출
