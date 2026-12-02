using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    /// <summary>
    /// 附图 A 的 HUD 皮肤：炭灰切角面板、米白文字、琥珀强调、青色能量。
    /// 面板/键帽/圆点/能量段都是运行时生成的精灵，不依赖美术资源。
    /// </summary>
    public static class HudSkin
    {
        public static readonly Color Charcoal = new Color(0.075f, 0.082f, 0.095f, 0.92f);
        public static readonly Color CharcoalSolid = new Color(0.075f, 0.082f, 0.095f, 1f);
        public static readonly Color Cream = new Color(0.96f, 0.93f, 0.86f, 1f);
        public static readonly Color Amber = new Color(0.95f, 0.71f, 0.26f, 1f);
        public static readonly Color Cyan = new Color(0.36f, 0.85f, 0.88f, 1f);
        public static readonly Color Muted = new Color(0.74f, 0.77f, 0.80f, 1f);
        public static readonly Color Track = new Color(0.16f, 0.18f, 0.21f, 1f);

        private static Sprite panelLeft;
        private static Sprite panelRight;
        private static Sprite keyCap;
        private static Sprite dot;
        private static Sprite pill;
        private static Sprite ring;

        /// <summary>左下/右下带 45° 切角的炭灰面板（9 宫格，切角不随拉伸变形）。</summary>
        /// <summary>真正的 smoothstep（Mathf.SmoothStep 是在 from..to 之间插值，不是归一化）。</summary>
        private static float Ease(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static Sprite Panel(bool cutLeft)
        {
            if (cutLeft ? panelLeft != null : panelRight != null)
                return cutLeft ? panelLeft : panelRight;

            const int size = 128;
            const float cut = 24f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = cutLeft ? x : size - 1 - x;
                    float diagonal = cut - y;
                    bool inside = diagonal <= 0f || cx >= diagonal;
                    pixels[y * size + x] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(32f, 32f, 32f, 32f));
            sprite.name = cutLeft ? "Hud panel L" : "Hud panel R";
            if (cutLeft) panelLeft = sprite; else panelRight = sprite;
            return sprite;
        }

        /// <summary>键帽：圆角方块 + 底部一条更深的边，读起来像键盘按键。</summary>
        public static Sprite KeyCap()
        {
            if (keyCap != null)
                return keyCap;

            const int size = 96;
            const float radius = 14f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(radius - x, x - (size - 1 - radius));
                    float dy = Mathf.Max(radius - y, y - (size - 1 - radius));
                    float d = Mathf.Sqrt(Mathf.Max(0f, dx) * Mathf.Max(0f, dx) + Mathf.Max(0f, dy) * Mathf.Max(0f, dy));
                    float alpha = 1f - Ease(radius - 2f, radius + 1f, d);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            keyCap = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(20f, 20f, 20f, 20f));
            keyCap.name = "Hud key cap";
            return keyCap;
        }

        public static Sprite Dot()
        {
            if (dot != null)
                return dot;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = 1f - Ease(0.72f, 0.96f, d);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            dot = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            dot.name = "Hud dot";
            return dot;
        }

        /// <summary>空心圈：已损失的生命点。</summary>
        public static Sprite Ring()
        {
            if (ring != null)
                return ring;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = 1f - Ease(0.74f, 0.94f, d);
                    float inner = Ease(0.42f, 0.60f, d);
                    float alpha = outer * inner;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            ring = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            ring.name = "Hud ring";
            return ring;
        }

        public static Sprite Pill()
        {
            if (pill != null)
                return pill;

            const int w = 96;
            const int h = 48;
            const float radius = 20f;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(radius - x, x - (w - 1 - radius));
                    float dy = Mathf.Max(radius - y, y - (h - 1 - radius));
                    float d = Mathf.Sqrt(Mathf.Max(0f, dx) * Mathf.Max(0f, dx) + Mathf.Max(0f, dy) * Mathf.Max(0f, dy));
                    float alpha = 1f - Ease(radius - 2f, radius + 1f, d);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            pill = Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(24f, 24f, 24f, 24f));
            pill.name = "Hud pill";
            return pill;
        }

        public static RectTransform Root(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image PanelImage(Transform parent, string name, bool cutLeft, Color color)
        {
            var rect = Root(parent, name);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Panel(cutLeft);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image Box(Transform parent, string name, Sprite sprite, Color color)
        {
            var rect = Root(parent, name);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            // 小元素（键帽 / 提示条 / 圆点）直接拉伸，不做九宫格，避免细条上出现空带。
            image.type = Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(Transform parent, string name, Font font, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var rect = Root(parent, name);
            var text = rect.gameObject.AddComponent<Text>();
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
    }
}
