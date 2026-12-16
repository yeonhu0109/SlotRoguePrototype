using System;
using System.IO;
using System.Linq;
using SlotRogue.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stage = SlotRogue.Game.Stage;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 검증용: Play 없이 상점 1인칭 시점(월드 RenderTexture + 캔버스 UI 합성)을 PNG로 저장한다.
    /// 배치모드: -executeMethod SlotRogue.EditorTools.ShopCapture.CaptureShopViews -shotDir &lt;폴더&gt; [-scene &lt;씬&gt;]
    /// 씬은 저장하지 않는다 (카메라 리그·캔버스 설정은 메모리에서만 바뀜).
    /// </summary>
    public static class ShopCapture
    {
        public static void CaptureShopViews()
        {
            string dir = Arg("-shotDir") ?? "Temp/ShopShots";
            string scenePath = Arg("-scene") ?? ShopInstaller.DevScenePath;
            Directory.CreateDirectory(dir);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var stage = roots.SelectMany(r => r.GetComponentsInChildren<Stage>(true)).First();
            var area = roots.SelectMany(r => r.GetComponentsInChildren<ShopArea>(true)).First();

            var stand = area.StandPoint;
            var rig = stage.CameraRig.transform;
            // 1) 일어선 직후 시점 (받침대 쪽)
            Shot(dir, "fp_stand", stage, stand.position, stand.rotation);
            // 2) 왼쪽 카운터를 보는 시점
            var counterEye = stand.position + new Vector3(-2.2f, 0f, -1.2f);
            Shot(dir, "fp_counter", stage, counterEye, Quaternion.Euler(18f, -95f, 0f));
            // 3) 받침대 가까이 (조준 거리 안)
            Shot(dir, "fp_relic", stage, stand.position + new Vector3(0f, 0f, -2.3f), Quaternion.Euler(20f, 180f, 0f));
            // 4) 좌석 쪽을 돌아본 시점 (복귀 표식)
            Shot(dir, "fp_seat", stage, stand.position + new Vector3(0f, 0f, -1.6f), Quaternion.Euler(40f, 0f, 0f));
            rig.SetPositionAndRotation(stage.CameraRig.SeatPose.position, stage.CameraRig.SeatPose.rotation);
            Debug.Log($"[ShopCapture] {dir}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Shot(string dir, string name, Stage stage, Vector3 pos, Quaternion rot)
        {
            stage.CameraRig.transform.SetPositionAndRotation(pos, rot);
            stage.WorldCamera.Render(); // → WorldView.renderTexture

            var canvas = stage.Canvas;
            var go = new GameObject("CaptureUiCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << LayerMask.NameToLayer("UI");
            cam.orthographic = true;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;

            var oldMode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;
            Canvas.ForceUpdateCanvases();
            foreach (var t in canvas.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());

            canvas.renderMode = oldMode;
            canvas.worldCamera = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(go);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
