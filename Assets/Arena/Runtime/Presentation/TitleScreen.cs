using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    /// <summary>
    /// 开始界面：运行时搭建，不依赖场景里的布局。
    /// 全屏压暗 + 标题 + 副标题 + 最佳距离 + 闪烁的开始提示 + 操作行。
    /// 只在 Ready 阶段显示，跑起来就隐藏。
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        private static readonly Color Backdrop = new Color(0.035f, 0.043f, 0.055f, 0.72f);
        private static readonly Color Ink = new Color(0.96f, 0.94f, 0.89f, 1f);
        private static readonly Color Accent = new Color(0.25f, 0.82f, 0.86f, 1f);
        private static readonly Color Warm = new Color(1f, 0.70f, 0.33f, 1f);
        private static readonly Color Muted = new Color(0.62f, 0.66f, 0.71f, 1f);

        private Text bestLabel;
        private Text hintLabel;
        private float blink;

        public static TitleScreen Create(Canvas canvas, Font font)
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
            screen.Build(font);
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
            float alpha = 0.45f + Mathf.PingPong(blink * 0.8f, 0.55f);
            Color color = hintLabel.color;
            color.a = alpha;
            hintLabel.color = color;
        }

        private void Build(Font font)
        {
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            MakeStretch("Backdrop", transform, Backdrop);
            MakeText(transform, "Kicker", "ARENA  ·  单人竞技场", font, 16, Accent, new Vector2(0f, 212f), new Vector2(820f, 24f));
            MakeText(transform, "Title", "裂隙轨道协议", font, 68, Ink, new Vector2(0f, 140f), new Vector2(1100f, 96f));
            MakeImage("Rule", transform, new Vector2(0f, 84f), new Vector2(360f, 2f), Accent);
            MakeText(transform, "Subtitle", "忍者必须死3  ·  单人竞技场复刻", font, 20, Muted, new Vector2(0f, 42f), new Vector2(900f, 30f));
            bestLabel = MakeText(transform, "Best", "最佳距离   ——", font, 22, new Color(0.85f, 0.82f, 0.74f), new Vector2(0f, -26f), new Vector2(900f, 30f));
            hintLabel = MakeText(transform, "Hint", "回车   开始奔跑", font, 32, Warm, new Vector2(0f, -108f), new Vector2(700f, 44f));
            MakeText(transform, "Controls", "空格 跳跃   /   S 滑铲   /   W 落绳   /   J 回旋刃   /   K 脉冲   /   R 重开",
                font, 16, Muted, new Vector2(0f, -170f), new Vector2(1100f, 24f));

            // 右下角版本号：换 Play 会话后一眼就能看出跑的是不是新构建。
            Text build = MakeText(transform, "Build", $"v{Application.version}   ·   竞技场复刻", font, 14,
                new Color(0.45f, 0.50f, 0.56f), Vector2.zero, new Vector2(420f, 20f));
            var buildRect = (RectTransform)build.transform;
            buildRect.anchorMin = new Vector2(1f, 0f);
            buildRect.anchorMax = new Vector2(1f, 0f);
            buildRect.pivot = new Vector2(1f, 0f);
            buildRect.anchoredPosition = new Vector2(-28f, 20f);
        }

        private static Image MakeStretch(string name, Transform parent, Color color)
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
            return image;
        }

        private static Image MakeImage(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text MakeText(Transform parent, string name, string content, Font font, int size,
            Color color, Vector2 position, Vector2 rectSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = rectSize;

            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
