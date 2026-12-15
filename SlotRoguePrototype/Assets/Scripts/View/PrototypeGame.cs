using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// IMGUI 기반 임시 화면. 씬 세팅 없이 Play 시 자동 생성된다.
    /// 로직은 전부 SlotRogue.Core에 있고, 여기서는 그리기와 입력 전달만 한다.
    /// </summary>
    public sealed class PrototypeGame : MonoBehaviour
    {
        const float RefWidth = 1280f;
        const float RefHeight = 720f;

        static readonly Dictionary<SymbolType, Color> SymbolColors = new Dictionary<SymbolType, Color>
        {
            { SymbolType.Revolver, new Color(0.85f, 0.85f, 0.9f) },
            { SymbolType.SteelChip, new Color(0.55f, 0.7f, 0.95f) },
            { SymbolType.BloodKnife, new Color(0.95f, 0.35f, 0.35f) },
            { SymbolType.Joker, new Color(0.8f, 0.5f, 0.95f) },
            { SymbolType.RussianRoulette, new Color(1f, 0.6f, 0.25f) },
            { SymbolType.GoldenChip, new Color(1f, 0.85f, 0.3f) },
            { SymbolType.DoubleDown, new Color(0.4f, 0.95f, 0.6f) },
            { SymbolType.DealerEye, new Color(0.4f, 0.9f, 0.95f) },
        };

        Run run;
        int copySourceIndex = -1; // 조커 사용 중: 복제 대상 선택 대기
        System.Action pendingAction; // IMGUI 이벤트 도중 상태를 바꾸면 레이아웃이 깨지므로 Update에서 실행
        Font font;
        GUIStyle label, header, cell, cardButton, logStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<PrototypeGame>() != null) return;
            new GameObject("SlotRoguePrototype").AddComponent<PrototypeGame>();
        }

        void Awake()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.05f, 0.06f);

            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Arial" }, 16);
            NewRun();
        }

        void NewRun()
        {
            run = new Run(new SystemRandom());
            copySourceIndex = -1;
        }

        void Do(System.Action action) => pendingAction = action;

        void Update()
        {
            if (pendingAction == null) return;
            var action = pendingAction;
            pendingAction = null;
            action();
            run.Refresh();
        }

        void EnsureStyles()
        {
            if (label != null) return;
            GUI.skin.font = font;
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, richText = true, wordWrap = true };
            header = new GUIStyle(label) { fontSize = 22, fontStyle = FontStyle.Bold };
            cell = new GUIStyle(GUI.skin.box) { font = font, fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            cardButton = new GUIStyle(GUI.skin.button) { font = font, fontSize = 14, wordWrap = true, alignment = TextAnchor.UpperLeft, richText = true };
            logStyle = new GUIStyle(label) { fontSize = 14 };
        }

        void OnGUI()
        {
            EnsureStyles();
            GUI.skin.font = font;
            float s = Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));

            switch (run.Phase)
            {
                case RunPhase.Battle: DrawBattle(); break;
                case RunPhase.Reward: DrawReward(); break;
                default: DrawEnd(); break;
            }
        }

        // ───────────── 전투 화면 ─────────────

        void DrawBattle()
        {
            var b = run.Battle;

            GUILayout.BeginArea(new Rect(20, 16, 800, 690));
            DrawEnemyPanel(b);
            GUILayout.Space(8);
            DrawPlayerPanel(b);
            GUILayout.Space(8);
            DrawSlot(b);
            GUILayout.Space(8);
            DrawHand(b);
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(840, 16, 420, 690));
            DrawLog(b);
            GUILayout.EndArea();
        }

        void DrawEnemyPanel(Battle b)
        {
            var e = b.Enemy;
            GUILayout.Label($"[{run.Floor + 1}/{EnemyRoster.Count}층] {e.Name}", header);
            GUILayout.Label(
                $"HP <b>{e.Hp}/{e.MaxHp}</b>   방어 {e.Block}   판돈(공격력) +{e.Strength}", label);
            int preview = b.PreviewEnemyDamage();
            string dmgNote = e.CurrentIntent.Damage > 0 ? $"  → 예상 피해 <color=#ff7070>{preview}</color>" : "";
            GUILayout.Label($"의도: <color=#ffd060>{e.CurrentIntent.Describe(e.Strength)}</color>{dmgNote}", label);
        }

        void DrawPlayerPanel(Battle b)
        {
            var p = b.Player;
            GUILayout.Label(
                $"나  HP <b>{p.Hp}/{p.MaxHp}</b>   방어 {b.Block}   AP <b>{b.Ap}</b>/{Battle.BaseAp}   " +
                $"칩 {p.Chips}   리롤 토큰 {p.RerollTokens}   잭팟 {b.JackpotGauge}/{Battle.JackpotMax}", label);

            var status = new List<string>();
            if (b.PendingMultiplier > 1f) status.Add($"다음 공격 x{b.PendingMultiplier:0.##}");
            if (b.Thorns > 0) status.Add($"반격 {b.Thorns}");
            if (b.EnemyWeaken > 0f) status.Add($"적 약화 {b.EnemyWeaken * 100f:0}%");
            if (b.NegateNextAttack) status.Add("다음 적 공격 무력화");
            if (status.Count > 0) GUILayout.Label("상태: " + string.Join(", ", status), label);
        }

        void DrawSlot(Battle b)
        {
            var winningLines = new HashSet<int>();
            foreach (var r in b.LastResults) winningLines.Add(r.LineIndex);

            GUILayout.BeginHorizontal();

            // 그리드
            GUILayout.BeginVertical(GUILayout.Width(420));
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                GUILayout.BeginHorizontal();
                for (int reel = 0; reel < SlotMachine.Reels; reel++)
                {
                    string text = "?";
                    var prev = GUI.color;
                    if (b.HasSpun)
                    {
                        var sym = b.Slot.Get(row, reel);
                        text = CardDatabase.SymbolName(sym);
                        GUI.color = SymbolColors[sym];
                    }
                    if (winningLines.Contains(row)) text = $"<b>[{text}]</b>";
                    GUILayout.Box(text, cell, GUILayout.Width(132), GUILayout.Height(46));
                    GUI.color = prev;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            // 스핀 버튼
            GUILayout.BeginVertical(GUILayout.Width(340));
            if (b.Phase == BattlePhase.Spin)
            {
                GUI.enabled = !b.HasSpun;
                if (GUILayout.Button("스핀", GUILayout.Height(40))) Do(() => b.Spin());

                GUI.enabled = b.CanReroll;
                string rerollCost = b.Player.RerollTokens > 0 ? "리롤 토큰 1" : $"칩 {Battle.RerollChipCost}";
                if (GUILayout.Button($"리롤 ({rerollCost})", GUILayout.Height(40))) Do(() => b.Reroll());

                GUI.enabled = b.HasSpun;
                if (GUILayout.Button("정산 → 카드 획득", GUILayout.Height(40))) Do(() => b.Collect());
                GUI.enabled = true;

                GUILayout.Label("2매치 = 기본 카드, 3매치 = 강화 카드\n2라인 이상 = 칩 + 잭팟 게이지", logStyle);
            }
            else
            {
                if (b.LastResults.Count == 0) GUILayout.Label("이번 스핀: 꽝", label);
                foreach (var r in b.LastResults)
                    GUILayout.Label($"{r.LineIndex + 1}번 라인: {CardDatabase.SymbolName(r.Symbol)} {r.Count}매치", label);
            }
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
        }

        void DrawHand(Battle b)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"손패 {b.Hand.Count}/{Battle.HandLimit}", header, GUILayout.Width(200));
            if (copySourceIndex >= 0)
            {
                GUILayout.Label("<color=#d080ff>복제할 카드를 고르세요</color>", label, GUILayout.Width(260));
                if (GUILayout.Button("취소", GUILayout.Width(80))) Do(() => copySourceIndex = -1);
            }
            GUILayout.FlexibleSpace();
            GUI.enabled = b.Phase == BattlePhase.Action && copySourceIndex < 0;
            if (GUILayout.Button("턴 종료", GUILayout.Width(140), GUILayout.Height(34))) Do(() => b.EndTurn());
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            const int perRow = 4;
            for (int start = 0; start < b.Hand.Count; start += perRow)
            {
                GUILayout.BeginHorizontal();
                for (int i = start; i < Mathf.Min(start + perRow, b.Hand.Count); i++)
                    DrawCard(b, i);
                GUILayout.EndHorizontal();
            }
        }

        void DrawCard(Battle b, int i)
        {
            var c = b.Hand[i];
            bool targeting = copySourceIndex >= 0;
            GUI.enabled = targeting
                ? i != copySourceIndex && Battle.IsValidCopyTarget(c)
                : b.CanPlay(i) && (!c.CopiesCard || b.HasCopyTarget(i));

            var prev = GUI.color;
            GUI.color = SymbolColors[c.Symbol];
            string title = c.Upgraded ? $"<b>{c.Name}</b>" : c.Name;
            if (GUILayout.Button($"{title}  [AP {c.Cost}]\n{c.Description}", cardButton, GUILayout.Width(192), GUILayout.Height(66)))
            {
                if (targeting)
                {
                    int source = copySourceIndex;
                    Do(() =>
                    {
                        b.PlayCard(source, i);
                        copySourceIndex = -1;
                    });
                }
                else if (c.CopiesCard) Do(() => copySourceIndex = i);
                else Do(() => b.PlayCard(i));
            }
            GUI.color = prev;
            GUI.enabled = true;
        }

        void DrawLog(Battle b)
        {
            GUILayout.Label("로그", header);
            GUILayout.BeginVertical(GUI.skin.box);
            foreach (var line in b.Log) GUILayout.Label(line, logStyle);
            GUILayout.EndVertical();

            GUILayout.Space(10);
            GUILayout.Label("심볼 풀 (릴 덱)", header);
            GUILayout.Label(PoolSummary(), logStyle);
        }

        string PoolSummary()
        {
            var parts = new List<string>();
            foreach (SymbolType s in System.Enum.GetValues(typeof(SymbolType)))
            {
                int n = run.Player.CountOf(s);
                if (n > 0) parts.Add($"{CardDatabase.SymbolName(s)} ×{n}");
            }
            return string.Join("\n", parts) + $"\n(총 {run.Player.Pool.Count})";
        }

        // ───────────── 보상 / 종료 화면 ─────────────

        void DrawReward()
        {
            GUILayout.BeginArea(new Rect(240, 60, 800, 620));
            GUILayout.Label($"{run.Battle.Enemy.Name} 격파!  (다음 층 진입 시 HP +{Run.RewardHeal})", header);
            GUILayout.Space(10);

            GUILayout.Label($"릴에 심볼 추가 (×{Run.CopiesPerReward}):", label);
            GUILayout.BeginHorizontal();
            foreach (var s in run.RewardChoices)
            {
                var basic = CardDatabase.Get(s, false);
                var plus = CardDatabase.Get(s, true);
                var prev = GUI.color;
                GUI.color = SymbolColors[s];
                if (GUILayout.Button($"<b>{CardDatabase.SymbolName(s)}</b>\n{basic.Name}: {basic.Description}\n{plus.Name}: {plus.Description}",
                        cardButton, GUILayout.Width(250), GUILayout.Height(110)))
                {
                    Do(() => run.TakeSymbol(s));
                }
                GUI.color = prev;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(16);
            GUILayout.Label($"또는 심볼 1개 제거 (풀 최소 {Run.MinPoolSize}개):", label);
            GUILayout.BeginHorizontal();
            foreach (SymbolType s in System.Enum.GetValues(typeof(SymbolType)))
            {
                int n = run.Player.CountOf(s);
                if (n == 0) continue;
                GUI.enabled = run.CanRemove(s);
                if (GUILayout.Button($"{CardDatabase.SymbolName(s)} ×{n}", GUILayout.Height(36))) Do(() => run.RemoveSymbol(s));
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Space(16);
            if (GUILayout.Button("건너뛰기", GUILayout.Width(160), GUILayout.Height(36))) Do(() => run.SkipReward());
            GUILayout.EndArea();
        }

        void DrawEnd()
        {
            GUILayout.BeginArea(new Rect(440, 240, 400, 240));
            string msg = run.Phase == RunPhase.Victory ? "심연의 딜러를 꺾었다! 런 클리어" : "칩이 바닥났다... 패배";
            GUILayout.Label(msg, header);
            GUILayout.Label($"도달 층: {run.Floor + 1}/{EnemyRoster.Count}", label);
            GUILayout.Space(16);
            if (GUILayout.Button("새 런 시작", GUILayout.Height(44))) Do(NewRun);
            GUILayout.EndArea();
        }
    }
}
