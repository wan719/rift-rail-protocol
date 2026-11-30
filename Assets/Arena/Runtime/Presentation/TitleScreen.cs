using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    /// <summary>
    /// 开始界面：运行时搭建，不依赖场景布局。
    /// 版式照参考图：左侧信息块（kicker → 大标题 → 强调线 → 实心 CTA → 最佳距离），右侧留给跑者。
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.96f, 0.93f, 0.85f, 1f);
        private static readonly Color Accent = new Color(0.25f, 0.82f, 0.86f, 1f);
        private static readonly Color Warm = new Color(1f, 0.66f, 0.25f, 1f);
        private static readonly Color Muted = new Color(0.70f, 0.74f, 0.79f, 1f);
        private static readonly Color PanelFill = new Color(0.10f, 0.055f, 0.025f, 0.96f);

        private const float LeftMargin = 90f;

        private Text bestLabel;
        private Text hintLabel;
        private float blink;

        public static TitleScreen Create(Canvas canvas, Font font, bool opaque = false)
        {
            var root = new GameObject("Title Screen", typeof(RectTransform));
            root.layer = canvas.gameObject.layer;
            root.transform.SetParent(canvas.transform, false);

            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var screen = root.AddComponent<TitleScreen>();
            screen.Build(font, opaque);
            return screen;
        }

        public void SetBest(int metres)
        {
            if (bestLabel != null)
                bestLabel.text = metres > 0 ? $"最佳距离   {metres:0000} 米" : "最佳距离   ——";
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
        }

        private void Update()
        {
            if (hintLabel == null)
                return;

            blink += Time.unscaledDeltaTime;
            float alpha = 0.55f + Mathf.PingPong(blink * 0.7f, 0.45f);
            Color color = hintLabel.color;
            color.a = alpha;
            hintLabel.color = color;
        }

        private void Build(Font font, bool opaque)
        {
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 编辑器预览用不透明底：把场景里存的旧 UI 盖住，看到的就是开始界面本身。
            MakeStretch("Backdrop", transform, opaque
                ? new Color(0.016f, 0.021f, 0.030f, 1f)
                : new Color(0.02f, 0.026f, 0.034f, 0.42f));
            if (!opaque)
                MakeLeftShade();

            MakeText("Kicker", "单人竞技场", font, 30, new Color(0.88f, 0.95f, 0.98f),
                LeftMargin, 252f, 360f, FontStyle.Normal);
            MakeAccentStrip(LeftMargin, 216f, 170f);

            MakeText("Title", "裂隙轨道协议", font, 92, Ink,
                LeftMargin - 4f, 138f, 900f, FontStyle.Bold);
            MakeRule(LeftMargin, 58f, 420f);

            MakeChamferPanel("Start", 470f, 90f, new Vector2(64f, -74f));
            hintLabel = MakeText("Hint", "回车   开始奔跑   »", font, 34, Warm,
                64f + 30f, -74f, 420f, FontStyle.Bold);

            bestLabel = MakeText("Best", "最佳距离   ——", font, 26, new Color(0.86f, 0.83f, 0.75f),
                LeftMargin, -178f, 520f, FontStyle.Normal);
            MakeRule(LeftMargin, -206f, 150f);

            Text build = MakeText("Build", $"v{Application.version}   ·   竞技场复刻", font, 14,
                new Color(0.45f, 0.50f, 0.56f), 0f, 0f, 420f, FontStyle.Normal);
            var buildRect = (RectTransform)build.transform;
            buildRect.anchorMin = new Vector2(1f, 0f);
            buildRect.anchorMax = new Vector2(1f, 0f);
            buildRect.pivot = new Vector2(1f, 0f);
            buildRect.anchoredPosition = new Vector2(-28f, 20f);
        }

        private void MakeStretch(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private void MakeLeftShade()
        {
            var go = new GameObject("Left shade", typeof(RectTransform));
            go.layer = transform.gameObject.layer;
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0.64f, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = go.AddComponent<Image>();
            image.sprite = GradientSprite();
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
        }

        private Text MakeText(string name, string content, Font font, int size, Color color,
            float x, float y, float width, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = transform.gameObject.layer;
            go.transform.SetParent(transform, false);

            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, size + 12f);

            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private void MakeRule(float x, float y, float width)
        {
            MakeBar("Rule", new Vector2(x, y), new Vector2(width, 2f), Accent);
            for (int i = 0; i < 3; i++)
                MakeBar($"Rule dash {i}", new Vector2(x + width + 14f + i * 16f, y), new Vector2(8f, 2f), Accent);
        }

        private void MakeAccentStrip(float x, float y, float width)
        {
            MakeBar("Accent", new Vector2(x, y), new Vector2(width, 3f), Accent);
            for (int i = 0; i < 3; i++)
                MakeBar($"Accent dash {i}", new Vector2(x + width + 16f + i * 18f, y), new Vector2(10f, 3f), Accent);
        }

        private void MakeBar(string name, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = transform.gameObject.layer;
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private void MakeChamferPanel(string name, float width, float height, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = transform.gameObject.layer;
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, height);

            var image = go.AddComponent<Image>();
            image.sprite = ChamferSprite((int)width, (int)height, 22, PanelFill, Warm, 3);
            image.raycastTarget = false;
        }

        private static Sprite chamfer;
        private static Sprite gradient;

        private static Sprite ChamferSprite(int width, int height, int cut, Color fill, Color border, int thickness)
        {
            if (chamfer != null)
                return chamfer;

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool inside = InsideChamfer(x, y, width, height, cut);
                    bool inner = InsideChamfer(x - thickness, y - thickness,
                        width - thickness * 2, height - thickness * 2, cut - thickness);
                    pixels[y * width + x] = inside ? (inner ? fill : border) : new Color(0f, 0f, 0f, 0f);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            chamfer = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f));
            return chamfer;
        }

        private static bool InsideChamfer(int x, int y, int width, int height, int cut)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
                return false;
            int edgeX = Mathf.Min(x, width - 1 - x);
            int edgeY = Mathf.Min(y, height - 1 - y);
            return edgeX + edgeY >= cut;
        }

        private static Sprite GradientSprite()
        {
            if (gradient != null)
                return gradient;

            const int width = 96;
            var texture = new Texture2D(width, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float t = x / (width - 1f);
                    float alpha = Mathf.Lerp(0.94f, 0f, t * t);
                    texture.SetPixel(x, y, new Color(0.012f, 0.016f, 0.024f, alpha));
                }
            }

            texture.Apply();
            gradient = Sprite.Create(texture, new Rect(0f, 0f, width, 4), new Vector2(0.5f, 0.5f));
            return gradient;
        }
    }
}
