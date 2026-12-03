using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    /// <summary>开始 / 结束界面共用的皮肤：深蓝渐变底、山形剪影、切角按钮、柔和阴影。</summary>
    public static class MenuSkin
    {
        public static readonly Color Ink = new Color(0.96f, 0.93f, 0.86f, 1f);
        public static readonly Color Amber = new Color(0.95f, 0.71f, 0.26f, 1f);
        public static readonly Color Muted = new Color(0.66f, 0.72f, 0.79f, 1f);
        public static readonly Color PanelFill = new Color(0.055f, 0.082f, 0.125f, 0.94f);
        public static readonly Color NavyTop = new Color(0.055f, 0.086f, 0.135f, 1f);
        public static readonly Color NavyBottom = new Color(0.115f, 0.165f, 0.235f, 1f);
        public static readonly Color FrameLine = new Color(0.85f, 0.88f, 0.91f, 0.55f);

        private static Sprite gradient;
        private static Sprite octagonFill;
        private static Sprite octagonFrame;
        private static Sprite thinFrame;
        private static Sprite mountains;
        private static Sprite shadow;

        public static Sprite Gradient()
        {
            if (gradient != null)
                return gradient;

            const int h = 256;
            var texture = new Texture2D(8, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[8 * h];
            for (int y = 0; y < h; y++)
            {
                float t = Mathf.Pow(y / (h - 1f), 1.25f);
                Color color = Color.Lerp(NavyBottom, NavyTop, t);
                for (int x = 0; x < 8; x++)
                    pixels[y * 8 + x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            gradient = Sprite.Create(texture, new Rect(0f, 0f, 8f, h), new Vector2(0.5f, 0.5f));
            gradient.name = "Menu gradient";
            return gradient;
        }

        /// <summary>四角切 45° 的按钮底板；filled=实心炭灰，否则只画琥珀描边。</summary>
        public static Sprite Octagon(bool filled)
        {
            if (filled ? octagonFill != null : octagonFrame != null)
                return filled ? octagonFill : octagonFrame;

            const int size = 128;
            const float cut = 22f;
            const float border = 3.5f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Min(x, size - 1 - x);
                    float dy = Mathf.Min(y, size - 1 - y);
                    bool inside = dx + dy >= cut;
                    bool edge = inside && (dx + dy < cut + border || dx < border || dy < border);
                    bool on = filled ? (inside && dx + dy >= cut + border) : edge;
                    pixels[y * size + x] = new Color32(255, 255, 255, on ? (byte)255 : (byte)0);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(26f, 26f, 26f, 26f));
            sprite.name = filled ? "Menu panel fill" : "Menu panel frame";
            if (filled) octagonFill = sprite; else octagonFrame = sprite;
            return sprite;
        }

        /// <summary>细边框（操作说明这类次级按钮）。</summary>
        public static Sprite ThinFrame()
        {
            if (thinFrame != null)
                return thinFrame;

            const int size = 128;
            const float cut = 14f;
            const float border = 2f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Min(x, size - 1 - x);
                    float dy = Mathf.Min(y, size - 1 - y);
                    bool inside = dx + dy >= cut;
                    bool edge = inside && (dx + dy < cut + border || dx < border || dy < border);
                    pixels[y * size + x] = new Color32(255, 255, 255, edge ? (byte)255 : (byte)0);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            thinFrame = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(18f, 18f, 18f, 18f));
            thinFrame.name = "Menu thin frame";
            return thinFrame;
        }

        /// <summary>底部山形剪影，一张宽图搞定。</summary>
        public static Sprite Mountains()
        {
            if (mountains != null)
                return mountains;

            const int w = 512;
            const int h = 160;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            var heights = new float[] { 0.18f, 0.52f, 0.34f, 0.62f, 0.28f, 0.48f, 0.22f, 0.58f, 0.30f, 0.44f, 0.20f };
            for (int x = 0; x < w; x++)
            {
                float t = x / (w - 1f) * (heights.Length - 1);
                int i = Mathf.FloorToInt(t);
                int j = Mathf.Min(i + 1, heights.Length - 1);
                float f = t - i;
                float ridge = Mathf.Lerp(heights[i], heights[j], f) * h;
                for (int y = 0; y < h; y++)
                {
                    bool inside = y < ridge;
                    pixels[y * w + x] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            mountains = Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0f));
            mountains.name = "Menu mountains";
            return mountains;
        }

        /// <summary>角色脚下的柔和阴影。</summary>
        public static Sprite Shadow()
        {
            if (shadow != null)
                return shadow;

            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy * 1.9f);
                    float alpha = Mathf.Clamp01(1f - d) * 0.55f;
                    alpha *= alpha;
                    pixels[y * size + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            shadow = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            shadow.name = "Menu shadow";
            return shadow;
        }

        public static RectTransform MakeRoot(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static UnityEngine.UI.Image MakeImage(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
        {
            var rect = MakeRoot(parent, name);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            image.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static UnityEngine.UI.Text MakeLabel(Transform parent, string name, Font font, int size, Color color,
            TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var rect = MakeRoot(parent, name);
            var text = rect.gameObject.AddComponent<UnityEngine.UI.Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = true;
            return text;
        }

        /// <summary>琥珀描边的实心按钮，返回可点区域。</summary>
        public static UnityEngine.UI.Button MakeButton(Transform parent, string name, Font font, string key, string label,
            Vector2 size, out UnityEngine.UI.Text labelText, out UnityEngine.UI.Image frameImage)
        {
            var root = MakeRoot(parent, name);
            root.sizeDelta = size;
            var hit = root.gameObject.AddComponent<UnityEngine.UI.Image>();
            hit.color = new Color(1f, 1f, 1f, 0.001f);
            hit.raycastTarget = true;

            frameImage = MakeImage(root, "Frame", Octagon(false), Amber, true);
            Stretch(frameImage.rectTransform);
            var fill = MakeImage(root, "Fill", Octagon(true), PanelFill, true);
            Stretch(fill.rectTransform, 3f);

            bool hasKey = !string.IsNullOrEmpty(key);

            var keyBack = MakeImage(root, "Key", HudSkin.KeyCap(), new Color(0.22f, 0.24f, 0.28f, 1f));
            var keyRect = keyBack.rectTransform;
            keyRect.anchorMin = keyRect.anchorMax = new Vector2(0f, 0.5f);
            keyRect.pivot = new Vector2(0.5f, 0.5f);
            keyRect.sizeDelta = new Vector2(size.y * 0.62f, size.y * 0.62f);
            keyRect.anchoredPosition = new Vector2(size.y * 0.5f, 0f);

            var keyText = MakeLabel(keyBack.transform, "Letter", font, Mathf.RoundToInt(size.y * 0.3f), Ink, TextAnchor.MiddleCenter);
            Stretch(keyText.rectTransform);
            keyText.fontStyle = FontStyle.Bold;
            keyText.text = key;

            var divider = MakeImage(root, "Divider", null, new Color(1f, 1f, 1f, 0.18f));
            var divRect = divider.rectTransform;
            divRect.anchorMin = divRect.anchorMax = new Vector2(0f, 0.5f);
            divRect.pivot = new Vector2(0.5f, 0.5f);
            divRect.sizeDelta = new Vector2(1.6f, size.y * 0.44f);
            divRect.anchoredPosition = new Vector2(size.y * 0.98f, 0f);

            labelText = MakeLabel(root, "Label", font, Mathf.RoundToInt(size.y * 0.36f), Ink, TextAnchor.MiddleLeft);
            var labelRect = labelText.rectTransform;
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 0.5f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.sizeDelta = new Vector2(size.x - size.y * 1.2f, size.y);
            labelRect.anchoredPosition = new Vector2(size.y * 1.16f, 0f);
            labelText.fontStyle = FontStyle.Bold;
            labelText.text = label;

            keyBack.gameObject.SetActive(hasKey);
            divider.gameObject.SetActive(hasKey);
            if (!hasKey)
            {
                labelRect.sizeDelta = new Vector2(size.x - 40f, size.y);
                labelRect.anchoredPosition = new Vector2(20f, 0f);
                labelText.alignment = TextAnchor.MiddleCenter;
                labelText.fontStyle = FontStyle.Normal;
            }
            else
            {
                labelRect.anchoredPosition = new Vector2(size.y * 1.16f, 0f);
            }

            return root.gameObject.AddComponent<UnityEngine.UI.Button>();
        }

        public static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
