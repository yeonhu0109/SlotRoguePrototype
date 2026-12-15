using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// [스텁] 손패 + 턴 종료. 손패 담당 에이전트가 교체한다.
    /// </summary>
    public sealed class HandView : GameModule
    {
        readonly List<Button> cards = new List<Button>();
        RectTransform row;
        Button endTurn;
        int copySource = -1;

        protected override void Build()
        {
            row = UIFactory.Rect(Rig.HandLayer, "HandRow");
            UIFactory.Place(row, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1400f, 230f));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.LowerCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;

            endTurn = UIFactory.Button(Rig.HandLayer, "EndTurn", "턴 종료", () =>
            {
                copySource = -1;
                Game.RequestEndTurn();
            });
            UIFactory.Place((RectTransform)endTurn.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 60f), new Vector2(240f, 90f));
        }

        protected override void OnBattleStarted(Battle battle) => Rebuild();
        protected override void OnStateChanged() => Rebuild();

        void Rebuild()
        {
            foreach (var c in cards) Destroy(c.gameObject);
            cards.Clear();
            var b = Battle;
            if (b == null) return;

            for (int i = 0; i < b.Hand.Count; i++)
            {
                int index = i;
                var def = b.Hand[i];
                var button = UIFactory.Button(row, def.Name, "", () => OnCardClicked(index), 22);
                ((RectTransform)button.transform).sizeDelta = new Vector2(160f, 220f);
                button.GetComponent<Image>().color = Color.Lerp(Theme.SymbolColor(def.Symbol), Color.black, 0.55f);

                var icon = UIFactory.Image(button.transform, "Icon", Color.white, ProceduralArt.SymbolIcon(def.Symbol), false);
                UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(80f, 80f));

                var label = button.GetComponentInChildren<Text>();
                label.text = $"<b>{def.Name}</b>  [{def.Cost}]\n<size=17>{def.Description}</size>";
                label.alignment = TextAnchor.UpperCenter;
                label.rectTransform.offsetMax = new Vector2(-8f, -96f);
                label.rectTransform.offsetMin = new Vector2(8f, 8f);
                cards.Add(button);
            }
        }

        void OnCardClicked(int index)
        {
            var b = Battle;
            if (copySource >= 0)
            {
                int source = copySource;
                copySource = -1;
                Game.RequestPlayCard(source, index);
                return;
            }
            if (b.Hand[index].CopiesCard) copySource = index;
            else Game.RequestPlayCard(index);
        }

        void Update()
        {
            var b = Battle;
            if (b == null) return;
            bool free = !Game.InputLocked && Game.Run.Phase == RunPhase.Battle && b.Phase == BattlePhase.Action;
            endTurn.interactable = free && copySource < 0;
            for (int i = 0; i < cards.Count && i < b.Hand.Count; i++)
            {
                var def = b.Hand[i];
                cards[i].interactable = free && (copySource >= 0
                    ? i != copySource && Battle.IsValidCopyTarget(def)
                    : b.CanPlay(i) && (!def.CopiesCard || b.HasCopyTarget(i)));
            }
        }
    }
}
