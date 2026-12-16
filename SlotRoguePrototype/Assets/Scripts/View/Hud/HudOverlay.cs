using System;
using System.Collections;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// OverlayLayer의 보상/승리/패배 화면. HudView가 Sequencer 안에서 Show를 돌린다(연출이 끝난 뒤 표시).
    /// 단축키: 보상 1/2/3 = 심볼 선택, S = 건너뛰기 / 런 종료 Enter = 새 런.
    /// </summary>
    public sealed class HudOverlay
    {
        readonly GameController game;
        readonly RectTransform layer;
        readonly MonoBehaviour host;
        RectTransform root;
        CanvasGroup group;
        RunPhase shownPhase = RunPhase.Battle;

        public HudOverlay(GameController game, RectTransform layer, MonoBehaviour host)
        {
            this.game = game;
            this.layer = layer;
            this.host = host;
        }

        public bool Visible => root != null;

        public IEnumerator Show(RunPhase phase)
        {
            DestroyNow();
            if (phase == RunPhase.Battle) yield break;
            shownPhase = phase;

            root = UIFactory.Rect(layer, "Overlay_" + phase);
            UIFactory.Stretch(root);
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            var dim = UIFactory.Image(root, "Dim", new Color(0.01f, 0.005f, 0.01f, phase == RunPhase.Reward ? 0.94f : 0.96f));
            UIFactory.Stretch(dim.rectTransform);
            var tint = phase == RunPhase.Defeat ? new Color(0.16f, 0f, 0.01f, 0.7f)
                : phase == RunPhase.Victory ? new Color(0.12f, 0.08f, 0.02f, 0.55f) : new Color(0.05f, 0.03f, 0.01f, 0.6f);
            var vig = UIFactory.Image(root, "Vignette", tint, HudArt.Vignette, false);
            vig.raycastTarget = false;
            UIFactory.Stretch(vig.rectTransform);

            var content = UIFactory.Rect(root, "Content");
            UIFactory.Stretch(content);
            if (phase == RunPhase.Reward) BuildReward(content);
            else BuildEnd(content, phase == RunPhase.Victory);

            yield return Tween.Run(0.3f, k =>
            {
                group.alpha = k;
                content.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, Ease.OutBack(k));
            }, Ease.OutQuad);
        }

        public void Hide()
        {
            if (root == null) return;
            var r = root;
            var g = group;
            root = null;
            group = null;
            shownPhase = RunPhase.Battle;
            g.interactable = false;
            g.blocksRaycasts = false;
            host.StartCoroutine(FadeOut(r, g));
        }

        void DestroyNow()
        {
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            root = null;
            group = null;
        }

        static IEnumerator FadeOut(RectTransform r, CanvasGroup g)
        {
            float a0 = g.alpha;
            yield return Tween.Run(0.25f, k => { if (g != null) g.alpha = a0 * (1f - k); });
            if (r != null) UnityEngine.Object.Destroy(r.gameObject);
        }

        /// <summary>단축키 처리 (HudView.Update에서 호출).</summary>
        public void HandleKeys()
        {
            if (root == null || game.InputLocked) return;
            var run = game.Run;
            if (shownPhase == RunPhase.Reward && run.Phase == RunPhase.Reward)
            {
                for (int i = 0; i < run.RewardChoices.Count && i < 3; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                    {
                        game.RequestTakeSymbol(run.RewardChoices[i]);
                        return;
                    }
                if (Input.GetKeyDown(KeyCode.S)) game.RequestSkipReward();
            }
            else if ((shownPhase == RunPhase.Victory || shownPhase == RunPhase.Defeat) &&
                     (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                game.RequestNewRun();
        }

        // ───────────── 보상 ─────────────

        void BuildReward(RectTransform content)
        {
            var run = game.Run;
            var player = run.Player;
            string enemy = game.Battle != null ? game.Battle.Enemy.Name : "";

            var title = HudUI.Label(content, "Title", $"{enemy} 격파!", 55, Theme.Gold);
            HudUI.Center(title.rectTransform, 0f, 438f, 1400f, 78f);
            int healed = Mathf.Min(player.MaxHp, player.Hp + Run.RewardHeal);
            var sub = HudUI.Label(content, "Sub",
                $"보상을 하나 고르세요   <color=#8fd18f>다음 층 진입 시 HP +{Run.RewardHeal}</color>  <size=18><color=#a09890>(HP {player.Hp} → {healed} / {player.MaxHp})</color></size>",
                22, Theme.Text);
            HudUI.Center(sub.rectTransform, 0f, 382f, 1500f, 40f);

            var choices = run.RewardChoices;
            for (int i = 0; i < choices.Count; i++)
            {
                var card = RewardCard(content, choices[i], i);
                float x = (i - (choices.Count - 1) * 0.5f) * 408f;
                HudUI.Center(card, x, 114f, 372f, 474f);
                host.StartCoroutine(SlideIn(card, i * 0.07f));
            }

            // 심볼 풀 요약 + 제거
            int poolSize = player.Pool.Count;
            bool canRemoveAny = poolSize > Run.MinPoolSize;
            var poolLabel = HudUI.Label(content, "PoolLabel",
                $"현재 심볼 풀 {poolSize}개 — 아이콘을 눌러 1개 <color=#ff7070>제거</color>" +
                (canRemoveAny ? "" : $"  <size=18><color=#a09890>(최소 {Run.MinPoolSize}개 유지 — 제거 불가)</color></size>"),
                22, Theme.Text);
            HudUI.Center(poolLabel.rectTransform, 0f, -170f, 1400f, 36f);

            var types = (SymbolType[])Enum.GetValues(typeof(SymbolType));
            int shown = 0;
            foreach (var s in types) if (player.CountOf(s) > 0) shown++;
            int col = 0;
            foreach (var s in types)
            {
                int n = player.CountOf(s);
                if (n == 0) continue;
                var b = RemoveButton(content, s, n, run.CanRemove(s));
                HudUI.Center((RectTransform)b.transform, (col - (shown - 1) * 0.5f) * 132f, -264f, 120f, 132f);
                col++;
            }

            var skip = UIFactory.Button(content, "Skip", "건너뛰기  <size=16><color=#a09890>[S]</color></size>", () => game.RequestSkipReward(), 22);
            HudUI.PixelButton(skip, new Color(0.16f, 0.12f, 0.1f), Theme.PanelBorder);
            HudUI.Center((RectTransform)skip.transform, 0f, -402f, 300f, 72f);
            skip.gameObject.AddComponent<HudHover>();
        }

        RectTransform RewardCard(RectTransform parent, SymbolType s, int index)
        {
            var color = Theme.SymbolColor(s);
            var bg = HudUI.Panel(parent, "Reward_" + s, Color.Lerp(color, Color.black, 0.86f), color);
            bg.raycastTarget = true;
            var button = bg.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            button.colors = colors;
            button.onClick.AddListener(() => game.RequestTakeSymbol(s));
            bg.gameObject.AddComponent<HudHover>().Scale = 1.04f;
            var rt = bg.rectTransform;

            var glow = HudUI.Icon(rt, "Glow", ProceduralArt.SoftGlow, new Color(color.r, color.g, color.b, 0.45f));
            HudUI.Center(glow.rectTransform, 0f, 144f, 192f, 192f);
            var iconSprite = ProceduralArt.SymbolIcon(s);
            var icon = HudUI.Icon(rt, "Icon", iconSprite, Color.white);
            var iconSize = HudUI.PixelSize(iconSprite);
            HudUI.Center(icon.rectTransform, 0f, 144f, iconSize.x, iconSize.y);

            var name = HudUI.Label(rt, "Name", CardDatabase.SymbolName(s), 33, Theme.Text);
            HudUI.Center(name.rectTransform, 0f, 54f, 340f, 44f);
            var add = HudUI.Pill(rt, "AddPill", new Color(0.35f, 0.25f, 0.08f, 1f), Theme.Gold);
            HudUI.Center(add.rectTransform, 0f, 12f, 162f, 30f);
            var addText = HudUI.Label(add.rectTransform, "Text", $"심볼 ×{Run.CopiesPerReward} 추가", 16, Theme.Gold, TextAnchor.MiddleCenter, false);
            UIFactory.Stretch(addText.rectTransform);

            var line = UIFactory.Image(rt, "Divider", new Color(color.r, color.g, color.b, 0.5f));
            line.sprite = null; // 1픽셀(6단위) 두께 단색 선
            line.type = Image.Type.Simple;
            line.raycastTarget = false;
            HudUI.Center(line.rectTransform, 0f, -18f, 300f, 6f);

            CardBlock(rt, "기본", CardDatabase.Get(s, false), -72f, new Color(0.75f, 0.72f, 0.68f));
            CardBlock(rt, "강화", CardDatabase.Get(s, true), -158f, Theme.Gold);

            var key = HudUI.Label(rt, "Key", $"[{index + 1}]", 16, Theme.TextDim, TextAnchor.LowerRight, false);
            UIFactory.Place(key.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector2(60f, 24f));
            return rt;
        }

        static void CardBlock(RectTransform parent, string tag, CardDef def, float y, Color tagColor)
        {
            var tagBg = HudUI.Pill(parent, "Tag", new Color(tagColor.r * 0.25f, tagColor.g * 0.25f, tagColor.b * 0.25f, 1f), tagColor);
            HudUI.Center(tagBg.rectTransform, -132f, y + 18f, 60f, 30f);
            var tagText = HudUI.Label(tagBg.rectTransform, "Text", tag, 16, tagColor, TextAnchor.MiddleCenter, false);
            UIFactory.Stretch(tagText.rectTransform);

            var title = HudUI.Label(parent, "CardName", $"{def.Name}  <size=16><color=#c9b98a>AP {def.Cost}</color></size>", 22, Theme.Text, TextAnchor.MiddleLeft);
            HudUI.Center(title.rectTransform, 36f, y + 18f, 264f, 30f);
            var desc = HudUI.Label(parent, "Desc", def.Description, 16, new Color(0.82f, 0.79f, 0.74f), TextAnchor.UpperLeft, false);
            HudUI.Center(desc.rectTransform, 0f, y - 24f, 324f, 54f);
        }

        Button RemoveButton(RectTransform parent, SymbolType s, int count, bool enabled)
        {
            var color = Theme.SymbolColor(s);
            var bg = HudUI.Panel(parent, "Remove_" + s, Color.Lerp(color, Color.black, 0.85f), Color.Lerp(color, Color.black, 0.4f));
            bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            b.colors = colors;
            b.interactable = enabled;
            b.onClick.AddListener(() => game.RequestRemoveSymbol(s));
            bg.gameObject.AddComponent<HudHover>().Scale = 1.08f;

            var icon = HudUI.Icon(bg.rectTransform, "Icon", ProceduralArt.SymbolIcon(s), enabled ? Color.white : new Color(1f, 1f, 1f, 0.45f));
            var iconSize = HudUI.PixelSize(ProceduralArt.SymbolIcon(s)) * 0.5f; // 18텍셀 × 3단위 — 작은 칸이라 반 배율
            HudUI.Center(icon.rectTransform, 0f, 0f, iconSize.x, iconSize.y);
            var n = HudUI.Label(bg.rectTransform, "Count", $"×{count}", 16, Theme.Text);
            HudUI.Center(n.rectTransform, 0f, -42f, 100f, 24f);
            var name = HudUI.Label(bg.rectTransform, "Name", CardDatabase.SymbolName(s), 16, Theme.TextDim, TextAnchor.MiddleCenter, false);
            HudUI.Center(name.rectTransform, 0f, 42f, 110f, 24f);
            return b;
        }

        static IEnumerator SlideIn(RectTransform card, float delay)
        {
            var cg = card.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            var target = card.anchoredPosition;
            card.anchoredPosition = target + new Vector2(0f, -50f);
            if (delay > 0f) yield return new WaitForSeconds(delay);
            yield return Tween.Run(0.32f, k =>
            {
                if (card == null) return;
                cg.alpha = k;
                card.anchoredPosition = target + new Vector2(0f, -50f * (1f - k));
            }, Ease.OutCubic);
        }

        // ───────────── 승리/패배 ─────────────

        void BuildEnd(RectTransform content, bool victory)
        {
            var run = game.Run;
            var b = game.Battle;
            var color = victory ? Theme.Gold : Theme.Blood;

            var glow = HudUI.Icon(content, "Glow", ProceduralArt.SoftGlow, new Color(color.r, color.g, color.b, 0.25f));
            HudUI.Center(glow.rectTransform, 0f, 150f, 960f, 384f);
            var title = HudUI.Label(content, "Title", victory ? "런 클리어!" : "패배...", 110, color);
            HudUI.PixelShadow(title).effectDistance = new Vector2(10f, -10f);
            HudUI.Center(title.rectTransform, 0f, 150f, 1400f, 160f);

            string sub = victory
                ? "심연의 딜러까지 모두 쓰러뜨렸다. 테이블은 당신의 것."
                : $"{(b != null ? b.Enemy.Name : "딜러")}의 테이블에서 모든 것을 잃었다.";
            var subText = HudUI.Label(content, "Sub", sub, 33, Theme.Text);
            HudUI.Center(subText.rectTransform, 0f, 40f, 1400f, 44f);

            int floor = run.Floor + 1;
            string stats = $"도달 층 {floor} / {EnemyRoster.Count}" +
                           (b != null ? $"   ·   {b.Turn}턴   ·   HP {b.Player.Hp}/{b.Player.MaxHp}   ·   칩 {b.Player.Chips}" : "") +
                           $"   ·   심볼 풀 {run.Player.Pool.Count}개";
            var statsText = HudUI.Label(content, "Stats", stats, 22, Theme.TextDim);
            HudUI.Center(statsText.rectTransform, 0f, -20f, 1400f, 36f);

            // 층 진행 표시
            for (int i = 0; i < EnemyRoster.Count; i++)
            {
                bool reached = i < floor;
                bool cleared = victory || i < floor - 1;
                var pip = HudUI.Icon(content, "Pip", HudArt.Diamond, cleared ? Theme.Gold : reached ? Theme.Blood : new Color(0.3f, 0.28f, 0.28f));
                HudUI.Center(pip.rectTransform, (i - 1) * 54f, -84f, 30f, 42f);
            }

            var again = UIFactory.Button(content, "NewRun", "새 런 시작  <size=16><color=#a09890>[Enter]</color></size>", () => game.RequestNewRun(), 33);
            HudUI.PixelButton(again, new Color(0.16f, 0.12f, 0.1f), color);
            HudUI.Center((RectTransform)again.transform, 0f, -192f, 384f, 90f);
            again.gameObject.AddComponent<HudHover>();
        }
    }
}
