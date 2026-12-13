using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Cartoon UI built in code to match the pictures: soft fills with a thick dark outline.</summary>
    public static class UiKit
    {
        public static readonly Color32 Outline = new Color32(42, 16, 48, 255);
        public static readonly Color32 Pink = new Color32(242, 184, 224, 255);
        public static readonly Color32 Cream = new Color32(253, 240, 240, 255);
        public static readonly Color32 Grape = new Color32(126, 70, 172, 255);
        public static readonly Color32 Mint = new Color32(122, 214, 178, 255);
        public static readonly Color32 Gold = new Color32(255, 206, 84, 255);
        public static readonly Color32 Sky = new Color32(90, 205, 245, 255);
        public static readonly Color32 Red = new Color32(232, 64, 96, 255);
        public static readonly Color32 Orange = new Color32(255, 138, 56, 255);
        public static readonly Color32 Ink = new Color32(46, 24, 60, 255);
        public static readonly Color32 Shade = new Color32(24, 8, 36, 190);

        private const int RoundSize = 64;
        private const int RoundRadius = 24;

        private static Font font;
        private static Sprite circle, ring, rounded, lamp;

        public static Sprite Circle => circle != null ? circle : circle = Disc(128, d => Mathf.Clamp01(64f - d));
        public static Sprite Ring => ring != null ? ring
            : ring = Disc(128, d => Mathf.Min(Mathf.Clamp01(64f - d), Mathf.Clamp01(d - 55f)));
        /// <summary>A light: full in the middle, fading to nothing at the rim.</summary>
        public static Sprite Lamp => lamp != null ? lamp
            : lamp = Disc(128, d => Mathf.Clamp01((64f - d) / 30f));
        public static Sprite Rounded => rounded != null ? rounded : rounded = MakeRounded();

        public static Color GradeColor(HitGrade grade) =>
            grade == HitGrade.Perfect ? (Color)Gold : grade == HitGrade.Good ? (Color)Sky
            : grade == HitGrade.Ok ? (Color)Mint : grade == HitGrade.WrongTool ? (Color)Orange : (Color)Red;

        /// <summary>Makes the object a full-screen canvas designed at 1920 x 1080.</summary>
        public static Canvas MakeCanvas(GameObject go, int order = 0)
        {
            var canvas = go.GetComponent<Canvas>();
            if (canvas == null) canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Node(Transform parent, Vector2 position, Vector2 size, string name = "Node")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        /// <summary>A node that always fills its parent.</summary>
        public static RectTransform Fill(Transform parent, string name)
        {
            var rect = Node(parent, Vector2.zero, Vector2.zero, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }

        public static Image Box(Transform parent, Vector2 position, Vector2 size, Color color, Sprite sprite = null)
        {
            var image = Node(parent, position, size, "Box").gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image Sliced(Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = Box(parent, position, size, color, Rounded);
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>A rounded panel with a dark outline. Returns the inner fill.</summary>
        public static Image Card(Transform parent, Vector2 position, Vector2 size, Color fill)
        {
            var edge = Sliced(parent, position, size, Outline);
            return Sliced(edge.transform, Vector2.zero, size - new Vector2(12, 12), fill);
        }

        public static Text Label(Transform parent, string text, int size, Vector2 position, Vector2 area)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var label = Node(parent, position, area, "Text").gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.text = text;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Text with a dark edge, readable over any picture.</summary>
        public static Text Title(Transform parent, string text, int size, Vector2 position, Vector2 area)
        {
            var label = Label(parent, text, size, position, area);
            var edge = label.gameObject.AddComponent<Outline>();
            edge.effectColor = Outline;
            edge.effectDistance = new Vector2(3, -3);
            return label;
        }

        public static Button Button(Transform parent, string text, Vector2 position, Vector2 size, Color color, Action onClick)
        {
            EnsureEventSystem();
            var fill = Card(parent, position, size, color);
            var edge = fill.transform.parent.GetComponent<Image>();
            edge.raycastTarget = true;
            var button = edge.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                // Without this, Enter would press the last clicked button again.
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                onClick();
            });
            Label(fill.transform, text, 32, Vector2.zero, size).color = Ink;
            return button;
        }

        public static Slider Slider(Transform parent, Vector2 position, float width, float min, float max, float value,
            Action<float> onChange)
        {
            EnsureEventSystem();
            var root = Node(parent, position, new Vector2(width, 44), "Slider");
            var back = Card(root, Vector2.zero, new Vector2(width, 30), Grape);
            back.transform.parent.GetComponent<Image>().raycastTarget = true;

            var fillArea = Node(root, Vector2.zero, new Vector2(width - 20, 14), "FillArea");
            var fill = Box(fillArea, Vector2.zero, Vector2.zero, Gold);
            var handleArea = Node(root, Vector2.zero, new Vector2(width - 30, 44), "HandleArea");
            var handle = Box(handleArea, Vector2.zero, new Vector2(44, 0), Cream, Circle);
            handle.raycastTarget = true;

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            fill.rectTransform.sizeDelta = Vector2.zero;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => onChange(v));
            return slider;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private static Sprite Disc(int size, Func<float, float> alphaAtDistance)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var centre = new Vector2(size * 0.5f, size * 0.5f);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), centre);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alphaAtDistance(distance)) * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeRounded()
        {
            var texture = new Texture2D(RoundSize, RoundSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[RoundSize * RoundSize];
            for (var y = 0; y < RoundSize; y++)
            for (var x = 0; x < RoundSize; x++)
            {
                var px = x + 0.5f;
                var py = y + 0.5f;
                var corner = new Vector2(
                    Mathf.Clamp(px, RoundRadius, RoundSize - RoundRadius),
                    Mathf.Clamp(py, RoundRadius, RoundSize - RoundRadius));
                var alpha = Mathf.Clamp01(RoundRadius - Vector2.Distance(new Vector2(px, py), corner) + 0.5f);
                pixels[y * RoundSize + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var border = new Vector4(RoundRadius + 2, RoundRadius + 2, RoundRadius + 2, RoundRadius + 2);
            return Sprite.Create(texture, new Rect(0, 0, RoundSize, RoundSize), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }
    }
}
