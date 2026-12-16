using System;
using System.IO;
using SlotRogue.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 손패·HUD 프리팹을 만드는 에디터 헬퍼 (프로토타입 UIFactory/HudUI의 에디터판).
    /// 프리팹 빌더가 계층을 한 번 만들어 저장하면 그 프리팹이 원본이다. 좌표는 캔버스 1920×1080 단위.
    /// </summary>
    public static class HudUiBuilder
    {
        static int UiLayer => LayerMask.NameToLayer("UI");

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>앵커·피벗을 한 점(anchor)에 두고 위치/크기를 지정한다.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>앵커·피벗을 왼쪽 위로 두고 배치 (패널 내부 레이아웃용, y는 아래로 음수).</summary>
        public static RectTransform TopLeft(RectTransform rt, float x, float y, float w, float h) =>
            Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h));

        public static RectTransform Center(RectTransform rt, float x, float y, float w, float h) =>
            Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));

        /// <summary>Image. sprite가 9-slice 테두리를 가지면 Sliced.</summary>
        public static Image Img(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            if (sprite != null) rt.sizeDelta = sprite.rect.size * SlotRogue.Game.Stage.PixelScale;
            return img;
        }

        /// <summary>픽셀 아이콘 (비율 유지).</summary>
        public static Image Icon(Transform parent, string name, Sprite sprite, Color color)
        {
            var img = Img(parent, name, sprite, color);
            img.preserveAspect = true;
            return img;
        }

        /// <summary>
        /// 픽셀 폰트 라벨 (<see cref="HudLabel"/>): Shadow(검정, 폰트 1픽셀 = size/11 단위 아래-오른쪽) + Face 두 TMP.
        /// shadow == false면 Face만.
        /// </summary>
        public static HudLabel Label(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool shadow = true, float shadowDistance = -1f, bool wrap = true)
        {
            var rt = Node(parent, name);
            var label = rt.gameObject.AddComponent<HudLabel>();
            TextMeshProUGUI shadowText = null;
            if (shadow)
            {
                float d = shadowDistance > 0f ? shadowDistance : Mathf.Max(2f, Mathf.Round(size / 11f));
                shadowText = Tmp(rt, "Shadow", size, align, wrap);
                shadowText.rectTransform.offsetMin = new Vector2(d, -d);
                shadowText.rectTransform.offsetMax = new Vector2(d, -d);
            }
            var face = Tmp(rt, "Face", size, align, wrap);
            Set(label, "face", face);
            Set(label, "shadow", shadowText);
            label.Text = text;
            label.Color = color;
            return label;
        }

        static TextMeshProUGUI Tmp(RectTransform parent, string name, float size, TextAlignmentOptions align, bool wrap)
        {
            var rt = Stretch(Node(parent, name));
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
            t.fontSize = size;
            t.alignment = align;
            t.richText = true;
            t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>라벨의 두 TMP에 같은 설정을 적용 (자동 크기, 줄 간격 등).</summary>
        public static void ForBoth(HudLabel label, Action<TextMeshProUGUI> apply)
        {
            foreach (var t in label.GetComponentsInChildren<TextMeshProUGUI>(true)) apply(t);
        }

        /// <summary>픽셀 패널 배경 + 라벨 버튼 (프로토타입 UIFactory.Button + HudUI.PixelButton).</summary>
        public static Button PixelButton(Transform parent, string name, Sprite panel, string text, float fontSize, out HudLabel label)
        {
            var img = Img(parent, name, panel, Color.white, true);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            button.colors = colors;
            button.targetGraphic = img;
            label = Label(img.transform, "Label", text, fontSize, Theme.Text);
            Stretch(label.Rect);
            return button;
        }

        // ───────────── 직렬화 필드 연결 ─────────────

        public static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field) ?? throw new ArgumentException($"{target.GetType().Name}.{field} 없음");
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetInt(UnityEngine.Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field) ?? throw new ArgumentException($"{target.GetType().Name}.{field} 없음");
            prop.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetArray(UnityEngine.Object target, string field, UnityEngine.Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field) ?? throw new ArgumentException($"{target.GetType().Name}.{field} 없음");
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ───────────── 저장 / 씬 ─────────────

        /// <summary>계층을 프리팹으로 저장하고 메모리의 원본은 지운다 (같은 경로면 GUID 유지).</summary>
        public static GameObject SavePrefab(GameObject root, string path)
        {
            EnsureFolder(Path.GetDirectoryName(path));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
            UnityEngine.Object.DestroyImmediate(root);
            if (!ok) throw new InvalidOperationException($"프리팹 저장 실패: {path}");
            return prefab;
        }

        /// <summary>에셋 폴더를 (부모까지) AssetDatabase로 만든다. 경로 구분자는 '/'.</summary>
        public static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        /// <summary>현재 열린 씬의 Stage.</summary>
        public static SlotRogue.Game.Stage FindStage()
        {
            var stage = UnityEngine.Object.FindAnyObjectByType<SlotRogue.Game.Stage>(FindObjectsInactive.Include);
            if (stage == null) throw new InvalidOperationException("열린 씬에 Stage가 없음 (Casino 씬 또는 그 복사본을 열 것)");
            return stage;
        }

        /// <summary>prefab을 parent 아래에 프리팹 인스턴스로 배치 (씬 더티 표시, 저장은 하지 않음).</summary>
        public static GameObject PlacePrefab(string prefabPath, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new InvalidOperationException($"프리팹 없음: {prefabPath} (먼저 프리팹 빌드)");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetAsLastSibling();
            EditorSceneManager.MarkSceneDirty(go.scene);
            return go;
        }
    }
}
