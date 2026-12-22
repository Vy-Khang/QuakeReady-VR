using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace QuakeReady
{
    // A button that needs no EventSystem: QRUi.UpdateButtons checks the mouse every frame
    public class QRButton
    {
        public RectTransform rect;
        public Image image;
        public Text label;
        public System.Action onClick;
        public bool enabled = true;
        public Color normal = new Color(0.16f, 0.21f, 0.28f, 0.96f);
        public Color hover = new Color(0.93f, 0.52f, 0.14f, 1f);
        public Color off = new Color(0.13f, 0.13f, 0.15f, 0.7f);
    }

    // Builds screen UI in code (legacy Text, so no TextMeshPro import is needed)
    public static class QRUi
    {
        static Font font;
        static Sprite heart, circle;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static Canvas MakeCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // every panel fits on any window shape
            return canvas;
        }

        // a rectangle fixed to one point of its parent (anchor), size in canvas pixels
        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            var rt = (RectTransform)g.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        // a rectangle that fills its parent (with a margin)
        public static RectTransform Fill(string name, Transform parent, float margin)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            var rt = (RectTransform)g.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(margin, margin);
            rt.offsetMax = new Vector2(-margin, -margin);
            return rt;
        }

        public static Image Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            RectTransform rt = Rect(name, parent, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image FullScreen(string name, Transform parent, Color color)
        {
            RectTransform rt = Fill(name, parent, 0f);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // text that fills its parent
        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align, bool bold)
        {
            RectTransform rt = Fill("Text", parent, 10f);
            return AddText(rt, text, size, color, align, bold);
        }

        // text in its own rectangle
        public static Text TextBox(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
                                   string text, int fontSize, Color color, TextAnchor align, bool bold)
        {
            RectTransform rt = Rect(name, parent, anchor, pivot, pos, size);
            return AddText(rt, text, fontSize, color, align, bold);
        }

        static Text AddText(RectTransform rt, string text, int size, Color color, TextAnchor align, bool bold)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static QRButton Button(List<QRButton> list, string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
                                      string text, int fontSize, System.Action onClick)
        {
            var b = new QRButton();
            b.image = Panel(name, parent, anchor, pivot, pos, size, b.normal);
            b.rect = b.image.rectTransform;
            b.label = Label(b.rect, text, fontSize, Color.white, TextAnchor.MiddleCenter, true);
            b.onClick = onClick;
            if (list != null) list.Add(b);
            return b;
        }

        // hover colours + click. Returns true when a button was clicked this frame.
        public static bool UpdateButtons(List<QRButton> list)
        {
            if (list == null) return false;
            Vector2 mp = QRInput.MousePos();
            bool click = QRInput.MouseDown(0);
            QRButton hit = null;
            for (int i = 0; i < list.Count; i++)
            {
                QRButton b = list[i];
                if (b == null || b.rect == null) continue;
                bool over = b.enabled && b.rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(b.rect, mp, null);
                if (b.image != null) b.image.color = !b.enabled ? b.off : (over ? b.hover : b.normal);
                if (over && click) hit = b;
            }
            if (hit != null && hit.onClick != null)
            {
                hit.onClick();
                return true;
            }
            return false;
        }

        static Sprite MakeSprite(int n, System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    px[j * n + i] = pixel((i + 0.5f) / n, (j + 0.5f) / n);
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        // red heart (same shape as the Act 1 HUD)
        public static Sprite Heart
        {
            get
            {
                if (heart == null) heart = MakeSprite(96, (px, py) =>
                {
                    float u = px * 2.7f - 1.35f, v = py * 2.7f - 1.2f;
                    float a = u * u + v * v - 1f;
                    float f = a * a * a - u * u * v * v * v;
                    Color col = Color.Lerp(new Color(0.55f, 0.03f, 0.07f), new Color(0.98f, 0.18f, 0.22f), Mathf.Clamp01(0.55f + v * 0.35f - u * 0.12f));
                    col.a = Mathf.Clamp01(-f * 40f);
                    return col;
                });
                return heart;
            }
        }

        // white disc with a soft edge
        public static Sprite Circle
        {
            get
            {
                if (circle == null) circle = MakeSprite(96, (px, py) =>
                {
                    float d = Mathf.Sqrt((px - 0.5f) * (px - 0.5f) + (py - 0.5f) * (py - 0.5f)) * 2f;
                    return new Color(1f, 1f, 1f, Mathf.Clamp01((0.96f - d) * 20f));
                });
                return circle;
            }
        }
    }
}
