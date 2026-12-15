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

## 다음 후보
- 밸런스 플레이테스트 (카드 수급량 vs AP 3, 적 체력)
- 대각선 페이라인 해금, 유물, 상점
- 데이터(카드/적)를 ScriptableObject로 이전, IMGUI → uGUI/UI Toolkit + 릴 회전 연출
