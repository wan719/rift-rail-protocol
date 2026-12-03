using System;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    /// <summary>
    /// 开始界面（照参考图）：左侧立绘，右侧标题 / 最佳距离 / 开始奔跑 / 操作说明。
    /// 运行时搭建，不依赖场景布局；点按钮或按回车都能开始。
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        private Text bestLabel;
        private Text hintLabel;
        private GameObject controlsPanel;
        private ShowcaseStage stage;
        private Action onStart;
        private float blink;

        public static TitleScreen Create(Canvas canvas, Font font, ShowcaseStage stage, Action onStart)
        {
            var root = new GameObject("Title Screen", typeof(RectTransform));
            root.layer = canvas.gameObject.layer;
            root.transform.SetParent(canvas.transform, false);

            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var screen = root.AddComponent<TitleScreen>();
            screen.stage = stage;
            screen.onStart = onStart;
            screen.Build(font);
            return screen;
        }

        public void SetBest(int metres)
        {
            if (bestLabel != null)
                bestLabel.text = metres > 0 ? $"{metres:000} 米" : "——";
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
        }

        private void Update()
        {
            if (hintLabel != null)
            {
                blink += Time.unscaledDeltaTime;
                Color color = hintLabel.color;
                color.a = 0.55f + Mathf.PingPong(blink * 0.6f, 0.35f);
                hintLabel.color = color;
            }

            if (stage != null && UnityEngine.InputSystem.Pointer.current != null
                && UnityEngine.InputSystem.Pointer.current.press.isPressed)
            {
                float dx = UnityEngine.InputSystem.Pointer.current.delta.ReadValue().x;
                stage.Rotate(-dx * 0.4f);
            }
        }

        private void Build(Font font)
        {
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Image backdrop = MenuSkin.MakeImage(transform, "Backdrop", MenuSkin.Gradient(), Color.white);
            MenuSkin.Stretch(backdrop.rectTransform);

            Image range = MenuSkin.MakeImage(transform, "Mountains", MenuSkin.Mountains(), new Color(0.32f, 0.40f, 0.50f, 0.20f));
            var rangeRect = range.rectTransform;
            rangeRect.anchorMin = new Vector2(0f, 0f);
            rangeRect.anchorMax = new Vector2(1f, 0f);
            rangeRect.pivot = new Vector2(0.5f, 0f);
            rangeRect.offsetMin = new Vector2(-20f, 0f);
            rangeRect.offsetMax = new Vector2(20f, 240f);

            // 左侧立绘（阴影先画，角色贴图盖在上面）
            Image shadow = MenuSkin.MakeImage(transform, "Character Shadow", MenuSkin.Shadow(), new Color(1f, 1f, 1f, 0.85f));
            var shadowRect = shadow.rectTransform;
            shadowRect.anchorMin = shadowRect.anchorMax = new Vector2(0f, 0f);
            shadowRect.pivot = new Vector2(0.5f, 0.5f);
            shadowRect.sizeDelta = new Vector2(360f, 92f);
            shadowRect.anchoredPosition = new Vector2(360f, 74f);

            var stageRect = MenuSkin.MakeRoot(transform, "Character");
            stageRect.anchorMin = new Vector2(0f, 0f);
            stageRect.anchorMax = new Vector2(0f, 0f);
            stageRect.pivot = new Vector2(0.5f, 0f);
            stageRect.sizeDelta = new Vector2(520f, 620f);
            stageRect.anchoredPosition = new Vector2(360f, 40f);

            if (stage != null)
            {
                var raw = stageRect.gameObject.AddComponent<RawImage>();
                raw.texture = stage.Texture;
                raw.raycastTarget = false;
                raw.color = Color.white;
            }

            // 右侧信息列
            var column = MenuSkin.MakeRoot(transform, "Column");
            column.anchorMin = new Vector2(1f, 1f);
            column.anchorMax = new Vector2(1f, 1f);
            column.pivot = new Vector2(1f, 1f);
            column.sizeDelta = new Vector2(600f, 520f);
            column.anchoredPosition = new Vector2(-56f, -120f);

            Text title = MenuSkin.MakeLabel(column, "Title", font, 62, MenuSkin.Ink);
            title.fontStyle = FontStyle.Bold;
            title.text = "裂隙轨道协议";
            PinTopLeft(title.rectTransform, new Vector2(0f, 0f), new Vector2(600f, 84f));

            Image rule = MenuSkin.MakeImage(column, "Rule", null, MenuSkin.Amber);
            PinTopLeft(rule.rectTransform, new Vector2(0f, -82f), new Vector2(300f, 5f));

            Text subtitle = MenuSkin.MakeLabel(column, "Subtitle", font, 28, MenuSkin.Ink);
            subtitle.text = "单人竞技场";
            PinTopLeft(subtitle.rectTransform, new Vector2(2f, -102f), new Vector2(420f, 40f));

            Image bestPanel = MenuSkin.MakeImage(column, "Best Panel", null, MenuSkin.PanelFill);
            PinTopLeft(bestPanel.rectTransform, new Vector2(0f, -166f), new Vector2(500f, 76f));

            Image bestBar = MenuSkin.MakeImage(bestPanel.transform, "Bar", null, MenuSkin.Amber);
            var barRect = bestBar.rectTransform;
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 0.5f);
            barRect.sizeDelta = new Vector2(5f, 0f);
            barRect.anchoredPosition = Vector2.zero;

            Text bestCaption = MenuSkin.MakeLabel(bestPanel.transform, "Caption", font, 22, MenuSkin.Ink);
            bestCaption.text = "最佳距离";
            var capRect = bestCaption.rectTransform;
            capRect.anchorMin = capRect.anchorMax = new Vector2(0f, 0.5f);
            capRect.pivot = new Vector2(0f, 0.5f);
            capRect.sizeDelta = new Vector2(180f, 40f);
            capRect.anchoredPosition = new Vector2(28f, 0f);

            Image bestDivider = MenuSkin.MakeImage(bestPanel.transform, "Divider", null, new Color(1f, 1f, 1f, 0.18f));
            var bdRect = bestDivider.rectTransform;
            bdRect.anchorMin = bdRect.anchorMax = new Vector2(0f, 0.5f);
            bdRect.pivot = new Vector2(0.5f, 0.5f);
            bdRect.sizeDelta = new Vector2(1.6f, 40f);
            bdRect.anchoredPosition = new Vector2(212f, 0f);

            bestLabel = MenuSkin.MakeLabel(bestPanel.transform, "Best", font, 40, MenuSkin.Ink, TextAnchor.MiddleLeft);
            bestLabel.fontStyle = FontStyle.Bold;
            var bestRect = bestLabel.rectTransform;
            bestRect.anchorMin = bestRect.anchorMax = new Vector2(0f, 0.5f);
            bestRect.pivot = new Vector2(0f, 0.5f);
            bestRect.sizeDelta = new Vector2(260f, 50f);
            bestRect.anchoredPosition = new Vector2(236f, 0f);
            bestLabel.text = "——";

            Text startText;
            Image startFrame;
            UnityEngine.UI.Button start = MenuSkin.MakeButton(column, "Start", font, "Enter", "开始奔跑",
                new Vector2(500f, 84f), out startText, out startFrame);
            PinTopLeft((RectTransform)start.transform, new Vector2(0f, -286f), new Vector2(500f, 84f));
            start.onClick.AddListener(Begin);

            Text controlsText;
            Image controlsFrame;
            UnityEngine.UI.Button controls = MenuSkin.MakeButton(column, "Controls", font, "", "操作说明",
                new Vector2(320f, 58f), out controlsText, out controlsFrame);
            PinTopLeft((RectTransform)controls.transform, new Vector2(0f, -392f), new Vector2(320f, 58f));
            controlsFrame.color = MenuSkin.FrameLine;
            controlsText.fontSize = 22;
            controlsText.color = MenuSkin.Muted;
            controlsText.fontStyle = FontStyle.Normal;
            controls.onClick.AddListener(ToggleControls);

            BuildControls(column);

            hintLabel = MenuSkin.MakeLabel(transform, "Rotate Hint", font, 20, MenuSkin.Muted);
            hintLabel.text = "←   拖动旋转   →";
            var hintRect = hintLabel.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(0f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.sizeDelta = new Vector2(300f, 30f);
            hintRect.anchoredPosition = new Vector2(360f, 14f);
        }

        private void BuildControls(Transform column)
        {
            controlsPanel = MenuSkin.MakeRoot(column, "Controls Panel").gameObject;
            var rect = (RectTransform)controlsPanel.transform;
            PinTopLeft(rect, new Vector2(0f, -300f), new Vector2(500f, 200f));

            Image bg = MenuSkin.MakeImage(rect, "Bg", MenuSkin.Octagon(true), new Color(0.04f, 0.06f, 0.09f, 0.97f), true);
            MenuSkin.Stretch(bg.rectTransform);

            Font font = bestLabel.font;
            string[] lines =
            {
                "空格   跳跃 / 二段跳",
                "S        滑铲 · 绳上翻到绳下",
                "W       绳下翻回绳上",
                "J / K   回旋刃 / 脉冲",
                "R        重新开始",
            };

            for (int i = 0; i < lines.Length; i++)
            {
                Text line = MenuSkin.MakeLabel(rect, "Line " + i, font, 20, MenuSkin.Ink);
                line.text = lines[i];
                PinTopLeft(line.rectTransform, new Vector2(28f, -22f - i * 34f), new Vector2(440f, 30f));
            }

            controlsPanel.SetActive(false);
        }

        private void ToggleControls()
        {
            if (controlsPanel != null)
                controlsPanel.SetActive(!controlsPanel.activeSelf);
        }

        private void Begin()
        {
            if (onStart != null)
                onStart();
        }

        private static void PinTopLeft(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
