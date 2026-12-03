using System;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    /// <summary>
    /// 结束界面（照参考图）：左侧本次结束 / 总分 / 两个距离面板 / 重新开始，右侧立绘。
    /// </summary>
    public sealed class ResultScreen : MonoBehaviour
    {
        private Text scoreLabel;
        private Text distanceLabel;
        private Text bestLabel;
        private ShowcaseStage stage;
        private Action onRestart;
        private long shownScore = long.MinValue;
        private int shownDistance = int.MinValue;
        private int shownBest = int.MinValue;

        public static ResultScreen Create(Canvas canvas, Font font, ShowcaseStage stage, Action onRestart)
        {
            var root = new GameObject("Result Screen", typeof(RectTransform));
            root.layer = canvas.gameObject.layer;
            root.transform.SetParent(canvas.transform, false);

            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var screen = root.AddComponent<ResultScreen>();
            screen.stage = stage;
            screen.onRestart = onRestart;
            screen.Build(font);
            return screen;
        }

        public void SetData(long score, int distance, int best)
        {
            if (score != shownScore && scoreLabel != null)
            {
                shownScore = score;
                scoreLabel.text = score.ToString("N0");
            }

            if (distance != shownDistance && distanceLabel != null)
            {
                shownDistance = distance;
                distanceLabel.text = $"{distance} 米";
            }

            if (best != shownBest && bestLabel != null)
            {
                shownBest = best;
                bestLabel.text = $"{best} 米";
            }
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
        }

        private void Update()
        {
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

            // 右侧立绘（阴影先画）
            Image shadow = MenuSkin.MakeImage(transform, "Character Shadow", MenuSkin.Shadow(), new Color(1f, 1f, 1f, 0.85f));
            var shadowRect = shadow.rectTransform;
            shadowRect.anchorMin = shadowRect.anchorMax = new Vector2(1f, 0f);
            shadowRect.pivot = new Vector2(0.5f, 0.5f);
            shadowRect.sizeDelta = new Vector2(360f, 92f);
            shadowRect.anchoredPosition = new Vector2(-300f, 74f);

            var stageRect = MenuSkin.MakeRoot(transform, "Character");
            stageRect.anchorMin = new Vector2(1f, 0f);
            stageRect.anchorMax = new Vector2(1f, 0f);
            stageRect.pivot = new Vector2(0.5f, 0f);
            stageRect.sizeDelta = new Vector2(520f, 620f);
            stageRect.anchoredPosition = new Vector2(-300f, 40f);

            if (stage != null)
            {
                var raw = stageRect.gameObject.AddComponent<RawImage>();
                raw.texture = stage.Texture;
                raw.raycastTarget = false;
                raw.color = Color.white;
            }

            // 左侧信息列
            var column = MenuSkin.MakeRoot(transform, "Column");
            column.anchorMin = new Vector2(0f, 1f);
            column.anchorMax = new Vector2(0f, 1f);
            column.pivot = new Vector2(0f, 1f);
            column.sizeDelta = new Vector2(640f, 540f);
            column.anchoredPosition = new Vector2(90f, -96f);

            Text title = MenuSkin.MakeLabel(column, "Title", font, 58, MenuSkin.Ink);
            title.fontStyle = FontStyle.Bold;
            title.text = "本次结束";
            PinTopLeft(title.rectTransform, Vector2.zero, new Vector2(600f, 72f));

            Image rule = MenuSkin.MakeImage(column, "Rule", null, MenuSkin.Amber);
            PinTopLeft(rule.rectTransform, new Vector2(0f, -78f), new Vector2(170f, 5f));

            Text caption = MenuSkin.MakeLabel(column, "Score Caption", font, 22, MenuSkin.Ink);
            caption.text = "总分";
            PinTopLeft(caption.rectTransform, new Vector2(0f, -100f), new Vector2(300f, 30f));

            scoreLabel = MenuSkin.MakeLabel(column, "Score", font, 76, MenuSkin.Ink);
            scoreLabel.fontStyle = FontStyle.Bold;
            scoreLabel.text = "0";
            PinTopLeft(scoreLabel.rectTransform, new Vector2(0f, -126f), new Vector2(600f, 92f));

            distanceLabel = BuildStat(column, "This Distance", "本次距离", new Vector2(0f, -244f));
            bestLabel = BuildStat(column, "Best Distance", "最佳距离", new Vector2(320f, -244f));

            Text buttonText;
            Image buttonFrame;
            UnityEngine.UI.Button restart = MenuSkin.MakeButton(column, "Restart", font, "R", "重新开始",
                new Vector2(500f, 84f), out buttonText, out buttonFrame);
            PinTopLeft((RectTransform)restart.transform, new Vector2(0f, -352f), new Vector2(500f, 84f));
            restart.onClick.AddListener(() =>
            {
                if (onRestart != null)
                    onRestart();
            });
        }

        private Text BuildStat(Transform parent, string name, string caption, Vector2 position)
        {
            Image panel = MenuSkin.MakeImage(parent, name, null, MenuSkin.PanelFill);
            PinTopLeft(panel.rectTransform, position, new Vector2(300f, 72f));

            Image bar = MenuSkin.MakeImage(panel.transform, "Bar", null, MenuSkin.Amber);
            var barRect = bar.rectTransform;
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 0.5f);
            barRect.sizeDelta = new Vector2(5f, 0f);
            barRect.anchoredPosition = Vector2.zero;

            Text label = MenuSkin.MakeLabel(panel.transform, "Caption", bestLabel != null ? bestLabel.font : scoreLabel.font, 20, MenuSkin.Ink);
            label.text = caption;
            var labelRect = label.rectTransform;
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 0.5f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.sizeDelta = new Vector2(150f, 36f);
            labelRect.anchoredPosition = new Vector2(26f, 0f);

            Image divider = MenuSkin.MakeImage(panel.transform, "Divider", null, new Color(1f, 1f, 1f, 0.18f));
            var divRect = divider.rectTransform;
            divRect.anchorMin = divRect.anchorMax = new Vector2(0f, 0.5f);
            divRect.pivot = new Vector2(0.5f, 0.5f);
            divRect.sizeDelta = new Vector2(1.6f, 38f);
            divRect.anchoredPosition = new Vector2(150f, 0f);

            Text value = MenuSkin.MakeLabel(panel.transform, "Value", label.font, 32, MenuSkin.Ink, TextAnchor.MiddleLeft);
            value.fontStyle = FontStyle.Bold;
            value.text = "0 米";
            var valueRect = value.rectTransform;
            valueRect.anchorMin = valueRect.anchorMax = new Vector2(0f, 0.5f);
            valueRect.pivot = new Vector2(0f, 0.5f);
            valueRect.sizeDelta = new Vector2(200f, 48f);
            valueRect.anchoredPosition = new Vector2(170f, 0f);
            return value;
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
