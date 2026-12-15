using System.Collections;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// [스텁] 3D 슬롯 머신 + 스핀/리롤/정산 컨트롤. 슬롯 담당 에이전트가 교체한다.
    /// </summary>
    public sealed class SlotMachineView : GameModule
    {
        readonly Renderer[,] cells = new Renderer[SlotMachine.Rows, SlotMachine.Reels];
        Material blank;
        Button spinButton, rerollButton, collectButton;

        protected override void Build()
        {
            var cabinet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cabinet.name = "Cabinet";
            cabinet.transform.SetParent(Rig.SlotAnchor, false);
            cabinet.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            cabinet.transform.localScale = new Vector3(1.7f, 1.2f, 0.5f);
            cabinet.GetComponent<Renderer>().sharedMaterial = Materials.Lit(new Color(0.35f, 0.06f, 0.07f), 0.3f, 0.6f);

            blank = Materials.Unlit(new Color(0.12f, 0.12f, 0.14f));
            for (int row = 0; row < SlotMachine.Rows; row++)
            for (int reel = 0; reel < SlotMachine.Reels; reel++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = $"Cell_{row}_{reel}";
                Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(Rig.SlotAnchor, false);
                quad.transform.localPosition = new Vector3((reel - 1) * 0.42f, 0.6f + (1 - row) * 0.34f, -0.26f);
                quad.transform.localScale = new Vector3(0.3f, 0.3f, 1f);
                var r = quad.GetComponent<Renderer>();
                r.sharedMaterial = blank;
                cells[row, reel] = r;
            }

            spinButton = MakeButton("스핀", 160, () => Game.RequestSpin());
            rerollButton = MakeButton($"리롤", 60, () => Game.RequestReroll());
            collectButton = MakeButton("정산", -40, () => Game.RequestCollect());
        }

        Button MakeButton(string label, float y, System.Action onClick)
        {
            var b = UIFactory.Button(Rig.SlotUiLayer, label, label, onClick);
            UIFactory.Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-60f, y), new Vector2(240f, 80f));
            return b;
        }

        protected override void OnBattleStarted(Battle battle) => ShowBlank();

        protected override void OnBattleEvent(BattleEvent e)
        {
            if (e.Type == BattleEventType.Spun || e.Type == BattleEventType.Rerolled)
            {
                var snapshot = new SymbolType[SlotMachine.Rows, SlotMachine.Reels];
                for (int row = 0; row < SlotMachine.Rows; row++)
                for (int reel = 0; reel < SlotMachine.Reels; reel++)
                    snapshot[row, reel] = Battle.Slot.Get(row, reel);
                Sequencer.Enqueue(Reveal(snapshot));
            }
            else if (e.Type == BattleEventType.TurnStarted)
            {
                Sequencer.Enqueue(ShowBlank);
            }
        }

        IEnumerator Reveal(SymbolType[,] grid)
        {
            for (int reel = 0; reel < SlotMachine.Reels; reel++)
            {
                for (int row = 0; row < SlotMachine.Rows; row++)
                    cells[row, reel].sharedMaterial = Materials.Unlit(Color.white, ProceduralArt.SymbolTexture(grid[row, reel]));
                yield return new WaitForSeconds(0.15f);
            }
        }

        void ShowBlank()
        {
            foreach (var c in cells) c.sharedMaterial = blank;
        }

        void Update()
        {
            var b = Battle;
            if (b == null) return;
            bool free = !Game.InputLocked && Game.Run.Phase == RunPhase.Battle && b.Phase == BattlePhase.Spin;
            spinButton.interactable = free && !b.HasSpun;
            rerollButton.interactable = free && b.CanReroll;
            collectButton.interactable = free && b.HasSpun;
            string cost = b.Player.RerollTokens > 0 ? "토큰 1" : $"칩 {Battle.RerollChipCost}";
            rerollButton.GetComponentInChildren<Text>().text = $"리롤 ({cost})";
        }
    }
}
