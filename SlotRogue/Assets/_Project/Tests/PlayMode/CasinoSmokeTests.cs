using System.Collections;
using NUnit.Framework;
using SlotRogue.Core;
using SlotRogue.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SlotRogue.Tests
{
    /// <summary>
    /// Casino 씬 스모크 테스트: 씬을 열고 자동 플레이로 1층 전투 → 상점 → 2층 전투까지 간다.
    /// 그동안 에러/예외 로그가 하나라도 나오면 테스트 프레임워크가 실패 처리한다.
    /// </summary>
    public sealed class CasinoSmokeTests
    {
        const float TimeoutSeconds = 300f;

        [UnityTest]
        public IEnumerator Autoplay_ReachesShopThenNextFloor()
        {
            SceneManager.LoadScene("Casino");
            yield return null;
            yield return null;

            var game = GameManager.Instance;
            Assert.IsNotNull(game, "GameManager 없음");
            Assert.IsNotEmpty(game.Modules, "씬에 모듈이 없음");
            Assert.IsNotNull(game.Run, "런이 시작되지 않음");

            Time.timeScale = 4f;
            var pilot = AutoPilot.Drive(game, 0.05f);

            bool sawShop = false;
            float elapsed = 0f;
            while (elapsed < TimeoutSeconds)
            {
                var run = game.Run;
                if (run.Phase == RunPhase.Shop) sawShop = true;
                if (sawShop && run.Floor >= 1 && run.Phase == RunPhase.Battle) break;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"[Smoke] actions={pilot.Actions} floor={game.Run.Floor} phase={game.Run.Phase} realSeconds={elapsed:0.0}");

            Assert.IsTrue(sawShop, $"{TimeoutSeconds}초 안에 상점에 도달하지 못함");
            Assert.That(game.Run.Floor, Is.GreaterThanOrEqualTo(1), "다음 층 전투로 넘어가지 못함");
            Assert.AreEqual(RunPhase.Battle, game.Run.Phase);

            // 상점 후 전투 화면이 정상인지: 카메라가 좌석 자세, 월드 화면이 보임
            var stage = game.Stage;
            var seat = stage.CameraRig.SeatPose;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(Vector3.Distance(stage.WorldCamera.transform.position, seat.position), 0.05f, "카메라가 좌석으로 돌아오지 않음");
            Assert.IsTrue(stage.WorldView.isActiveAndEnabled, "월드 화면이 꺼져 있음");
        }

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;
    }
}
