using System;
using System.Collections;
using System.IO;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 검증용 자동 플레이 + 스크린샷. 명령줄 인자로만 켜진다 (일반 플레이에는 영향 없음).
    ///   -autopilot              : 자동으로 스핀/정산/카드 사용/턴 종료/상점 구매·떠나기
    ///   -autopilotDelay 0.5     : 행동 사이 대기(초)
    ///   -shotDir "경로"         : 행동 직후(연출 중)와 연출 종료 후 화면을 PNG로 저장
    ///   -shotCount 20           : 저장할 최대 장수. 다 찍으면 앱 종료
    /// </summary>
    public sealed class AutoPilot : MonoBehaviour
    {
        GameManager game;
        float delay = 0.5f;
        string shotDir;
        int shotCount = 20;
        int shotIndex;

        public static void InstallIfRequested(GameManager game)
        {
            if (!HasArg("-autopilot") && GetArg("-shotDir") == null) return;
            Application.runInBackground = true; // 검증 중 창 포커스를 잃어도 멈추지 않게
            var pilot = game.gameObject.AddComponent<AutoPilot>();
            pilot.game = game;
            if (float.TryParse(GetArg("-autopilotDelay"), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var d)) pilot.delay = d;
            pilot.shotDir = GetArg("-shotDir");
            if (int.TryParse(GetArg("-shotCount"), out var n)) pilot.shotCount = n;
            if (pilot.shotDir != null) Directory.CreateDirectory(pilot.shotDir);
        }

        bool forceDrive;

        /// <summary>테스트용: 명령줄 인자 없이 자동 플레이를 켠다 (스크린샷 없음).</summary>
        public static AutoPilot Drive(GameManager game, float delay)
        {
            var pilot = game.gameObject.AddComponent<AutoPilot>();
            pilot.game = game;
            pilot.delay = delay;
            pilot.forceDrive = true;
            return pilot;
        }

        /// <summary>지금까지 수행한 행동 수.</summary>
        public int Actions { get; private set; }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(1f);
            yield return Shot("start");
            bool drive = forceDrive || HasArg("-autopilot");
            while (true)
            {
                while (game.InputLocked) yield return null;
                yield return new WaitForSeconds(delay);
                if (!drive) { yield return Shot("idle"); continue; }

                string action = Act();
                Actions++;
                // 연출 도중 한 장, 연출이 끝난 뒤 한 장
                yield return new WaitForSeconds(0.25f);
                if (game.InputLocked) yield return Shot(action + "_mid");
                while (game.InputLocked) yield return null;
                yield return Shot(action);
            }
        }

        int shopVisit = -1;

        string Act()
        {
            var run = game.Run;
            var b = game.Battle;
            switch (run.Phase)
            {
                case RunPhase.Shop:
                    // 방문마다 살 수 있는 것 하나(가장 앞 진열)를 사고 떠난다
                    if (shopVisit != run.Floor)
                    {
                        shopVisit = run.Floor;
                        for (int i = 0; i < run.Shop.Items.Count; i++)
                            if (run.CanBuy(i)) { game.RequestBuy(i); return "buy"; }
                    }
                    game.RequestLeaveShop();
                    return "leave";
                case RunPhase.Victory:
                case RunPhase.Defeat:
                    game.RequestNewRun();
                    shopVisit = -1;
                    return "newrun";
            }

            if (b.Phase == BattlePhase.Spin)
            {
                if (!b.HasSpun) { game.RequestSpin(); return "spin"; }
                if (b.LastResults.Count == 0 && b.CanReroll && PaylineEvaluator.Evaluate(b.Slot).Count == 0)
                {
                    game.RequestReroll();
                    return "reroll";
                }
                game.RequestCollect();
                return "collect";
            }

            for (int i = 0; i < b.Hand.Count; i++)
            {
                if (!b.CanPlay(i)) continue;
                var card = b.Hand[i];
                if (card.CopiesCard)
                {
                    for (int t = 0; t < b.Hand.Count; t++)
                        if (t != i && Battle.IsValidCopyTarget(b.Hand[t])) { game.RequestPlayCard(i, t); return "copy"; }
                    continue;
                }
                game.RequestPlayCard(i);
                return "play";
            }
            game.RequestEndTurn();
            return "endturn";
        }

        IEnumerator Shot(string label)
        {
            if (shotDir == null) yield break;
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(shotDir, $"{shotIndex:000}_{label}.png");
            ScreenCapture.CaptureScreenshot(path);
            shotIndex++;
            if (shotIndex >= shotCount)
            {
                yield return null;
                yield return null; // 캡처 파일 기록 대기
                Application.Quit();
            }
        }

        static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
