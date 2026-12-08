using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RiftRail
{
    public sealed class ResultScreen : MonoBehaviour
    {
        private static readonly Vector2 LayoutSize = new Vector2(1120f, 620f);
        private static readonly Color Surface = new Color(0.043f, 0.071f, 0.106f, 0.97f);
        private static readonly Color Tile = new Color(0.08f, 0.13f, 0.18f, 1f);
        private static readonly Color Divider = new Color(0.28f, 0.41f, 0.49f, 0.54f);
        private static readonly Color Cool = new Color(0.59f, 0.83f, 0.89f, 1f);

        private RectTransform layout;
        private RectTransform portrait;
        private Text heading;
        private Text outcome;
        private Text failureContext;
        private Text progress;
        private Image guardianProgress;
        private Text score;
        private Text record;
        private Text distance;
        private Text bestDistance;
        private Text bestScore;
        private Text distanceScore;
        private Text pickupScore;
        private Text guardianScore;
        private Text characterName;
        private Image portraitTint;
        private Image characterRule;
        private ShowcaseStage stage;
        private Action onRestart;
        private Action onRetry;
        private Action onGuide;
        private bool dragging;

        public static ResultScreen Create(Canvas canvas, Font font, ShowcaseStage stage, Action onRestart, Action onRetry, Action onGuide)
        {
            var root = new GameObject("Result Screen", typeof(RectTransform));
            root.layer = canvas.gameObject.layer;
            root.transform.SetParent(canvas.transform, false);
            MenuSkin.Stretch((RectTransform)root.transform);

            var screen = root.AddComponent<ResultScreen>();
            screen.stage = stage;
            screen.onRestart = onRestart;
            screen.onRetry = onRetry;
            screen.onGuide = onGuide;
            screen.Build(font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            return screen;
        }

        public void SetData(RunnerController runner, RailBossEncounter encounter, int bestMetres, long previousBestScore)
        {
            bool completed = runner.Phase == RunnerController.RunPhase.Complete;
            heading.text = completed ? "奔跑完成" : "本局结束";
            outcome.text = completed ? "轨道已贯通" : runner.Failure;
            outcome.color = completed ? Cool : new Color(1f, 0.72f, 0.62f, 1f);
            outcome.gameObject.SetActive(!string.IsNullOrEmpty(outcome.text));
            failureContext.text = encounter != null ? encounter.FailureContext : string.Empty;
            progress.text = encounter != null ? $"守卫进度 {encounter.PassedBosses}/{encounter.BossCount}" : string.Empty;
            float fraction = encounter != null && encounter.BossCount > 0
                ? Mathf.Clamp01((float)encounter.PassedBosses / encounter.BossCount) : 0f;
            guardianProgress.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 148f * fraction);
            guardianProgress.transform.parent.gameObject.SetActive(encounter != null);

            long totalScore = encounter != null ? encounter.Score : 0;
            score.text = totalScore.ToString("N0");
            record.transform.parent.gameObject.SetActive(totalScore > previousBestScore);
            distance.text = $"{runner.Distance:N0} 米";
            bestDistance.text = $"{bestMetres:N0} 米";
            bestScore.text = Math.Max(totalScore, previousBestScore).ToString("N0");
            distanceScore.text = (encounter != null ? encounter.DistanceScore : 0).ToString("N0");
            pickupScore.text = (encounter != null ? (long)encounter.PickupScore + encounter.MobScore : 0).ToString("N0");
            guardianScore.text = (encounter != null ? encounter.CourseScore : 0).ToString("N0");

            var character = CharacterModels.Get(CharacterModels.ActiveId);
            characterName.text = character.Name;
            characterRule.color = character.Accent;
            portraitTint.color = Color.Lerp(new Color(0.38f, 0.53f, 0.62f), character.Accent, 0.30f);
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
        }

        private void OnEnable() => FitLayout();
        private void OnDisable() => dragging = false;
        private void OnRectTransformDimensionsChange() => FitLayout();

        private void FitLayout()
        {
            if (layout == null)
                return;

            Vector2 available = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(1f, Mathf.Min(available.x / (LayoutSize.x + 40f), available.y / (LayoutSize.y + 32f)));
            if (scale > 0f)
                layout.localScale = Vector3.one * scale;
        }

        private void Update()
        {
            Pointer pointer = Pointer.current;
            if (stage == null || pointer == null)
                return;

            if (pointer.press.wasPressedThisFrame)
                dragging = RectTransformUtility.RectangleContainsScreenPoint(portrait, pointer.position.ReadValue());

            if (!pointer.press.isPressed)
                dragging = false;
            if (dragging)
                stage.Rotate(-pointer.delta.ReadValue().x * 0.4f);
        }

        private void Build(Font font)
        {
            Image backdrop = MenuSkin.MakeImage(transform, "Backdrop", MenuSkin.Gradient(), new Color(0.48f, 0.60f, 0.73f));
            MenuSkin.Stretch(backdrop.rectTransform);
            var mountains = MenuSkin.MakeImage(transform, "Mountains", MenuSkin.Mountains(), new Color(0.07f, 0.14f, 0.21f, 0.72f));
            var range = mountains.rectTransform;
            range.anchorMin = Vector2.zero;
            range.anchorMax = Vector2.right;
            range.offsetMin = Vector2.zero;
            range.offsetMax = new Vector2(0f, 244f);

            layout = MenuSkin.MakeRoot(transform, "Layout");
            layout.anchorMin = layout.anchorMax = new Vector2(0.5f, 0.5f);
            layout.pivot = new Vector2(0.5f, 0.5f);
            layout.sizeDelta = LayoutSize;
            layout.anchoredPosition = Vector2.zero;

            var summary = Panel(layout, "Summary", 0f, 0f, 656f, 620f, Surface);
            Panel(summary, "Header Accent", 32f, 31f, 4f, 43f, MenuSkin.Amber);
            heading = Label(summary, "Title", font, "本局结束", 39, MenuSkin.Ink, 49f, 23f, 330f, 56f, true);
            outcome = Label(summary, "Outcome", font, "", 19, MenuSkin.Muted, 50f, 79f, 574f, 24f);
            failureContext = Label(summary, "Failure Context", font, "", 15, MenuSkin.Muted, 50f, 106f, 574f, 24f);
            progress = Label(summary, "Progress", font, "", 16, Cool, 416f, 32f, 208f, 24f, false, TextAnchor.MiddleRight);
            var progressTrack = Panel(summary, "Guardian Progress", 476f, 63f, 148f, 4f, Divider);
            guardianProgress = Panel(progressTrack, "Progress Fill", 0f, 0f, 0f, 4f, Cool).GetComponent<Image>();
            Panel(summary, "Header Rule", 32f, 136f, 592f, 1f, Divider);

            Label(summary, "Score Caption", font, "本局总分", 19, Cool, 32f, 147f, 160f, 28f, true);
            var badge = Panel(summary, "Record Badge", 506f, 147f, 118f, 31f, new Color(0.23f, 0.18f, 0.09f));
            record = Label(badge, "Record", font, "新纪录", 17, MenuSkin.Amber, 0f, 0f, 118f, 31f, true, TextAnchor.MiddleCenter);
            score = Label(summary, "Score", font, "", 68, MenuSkin.Ink, 29f, 178f, 596f, 79f, true);
            score.resizeTextForBestFit = true;
            score.resizeTextMinSize = 31;
            score.resizeTextMaxSize = 68;

            distance = Stat(summary, font, "This Distance", "本局距离", 32f);
            bestDistance = Stat(summary, font, "Best Distance", "最佳距离", 232f);
            bestScore = Stat(summary, font, "Best Score", "历史最高分", 432f);

            Panel(summary, "Breakdown Rule", 32f, 367f, 592f, 1f, Divider);
            Label(summary, "Breakdown Heading", font, "得分明细", 18, Cool, 32f, 378f, 190f, 28f, true);
            distanceScore = ScoreRow(summary, font, "Distance Points", "里程", 408f);
            pickupScore = ScoreRow(summary, font, "Pickup Points", "拾取与小怪", 443f);
            guardianScore = ScoreRow(summary, font, "Guardian Points", "守卫与奖励飞行", 478f);

            var retry = MakeButton(summary, "Retry", 32f, 345f, MenuSkin.Amber, onRetry);
            Label(retry, "Button Label", font, "立即重跑", 22, Surface, 0f, 1f, 345f, 31f, true, TextAnchor.MiddleCenter);
            Label(retry, "Retry Detail", font, "沿用当前角色", 13, Surface, 0f, 31f, 345f, 18f, false, TextAnchor.MiddleCenter);

            var restart = MakeButton(summary, "Restart", 389f, 235f, Tile, onRestart);
            var key = Panel(restart, "Key", 16f, 11f, 35f, 33f, Surface);
            Label(key, "Key Label", font, "R", 18, MenuSkin.Ink, 0f, 0f, 35f, 33f, true, TextAnchor.MiddleCenter);
            Label(restart, "Button Label", font, "返回选角", 20, MenuSkin.Ink, 64f, 0f, 154f, 55f, true);

            var characterPanel = Panel(layout, "Character Panel", 676f, 0f, 444f, 620f, Surface);
            var tint = Panel(characterPanel, "Portrait Background", 14f, 14f, 416f, 491f, Tile);
            portraitTint = tint.GetComponent<Image>();
            var bay = MenuSkin.MakeImage(tint, "Portrait Bay", MenuSkin.PortraitBay(), Color.white);
            MenuSkin.Stretch(bay.rectTransform);
            var shadow = MenuSkin.MakeImage(tint, "Character Shadow", MenuSkin.Shadow(), new Color(1f, 1f, 1f, 0.8f));
            Place(shadow.rectTransform, 88f, 399f, 240f, 66f);
            portrait = MenuSkin.MakeRoot(tint, "Character");
            Place(portrait, 24f, 12f, 368f, 460f);
            if (stage != null)
            {
                var raw = portrait.gameObject.AddComponent<RawImage>();
                raw.texture = stage.Texture;
                raw.raycastTarget = false;
                Label(characterPanel, "Rotate Hint", font, "拖动旋转角色", 15, MenuSkin.Muted, 270f, 556f, 146f, 28f, false, TextAnchor.MiddleRight);
            }
            characterRule = Panel(characterPanel, "Character Accent", 29f, 535f, 35f, 3f, Cool).GetComponent<Image>();
            characterName = Label(characterPanel, "Character Name", font, "", 30, MenuSkin.Ink, 29f, 548f, 190f, 43f, true);
            if (onGuide != null)
                Place(ControlGuide.BuildLauncher(characterPanel, font, onGuide), 282f, 28f, 134f, 34f);
            FitLayout();
        }

        private static RectTransform MakeButton(Transform parent, string name, float x, float width, Color color, Action action)
        {
            var rect = Panel(parent, name, x, 536f, width, 55f, color, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.94f, 0.79f);
            colors.pressedColor = new Color(0.79f, 0.72f, 0.58f);
            button.colors = colors;
            button.onClick.AddListener(() => action?.Invoke());
            return rect;
        }

        private static Text Stat(Transform parent, Font font, string name, string caption, float x)
        {
            var panel = Panel(parent, name, x, 273f, 192f, 76f, Tile);
            Label(panel, "Caption", font, caption, 16, MenuSkin.Muted, 13f, 8f, 164f, 23f);
            Text value = Label(panel, "Value", font, "", 26, MenuSkin.Ink, 13f, 35f, 164f, 32f, true);
            value.resizeTextForBestFit = true;
            value.resizeTextMinSize = 14;
            value.resizeTextMaxSize = 26;
            return value;
        }

        private static Text ScoreRow(Transform parent, Font font, string name, string caption, float y)
        {
            Label(parent, name + " Caption", font, caption, 17, MenuSkin.Muted, 32f, y, 330f, 30f);
            return Label(parent, name, font, "", 19, MenuSkin.Ink, 366f, y, 258f, 30f, false, TextAnchor.MiddleRight);
        }

        private static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, Color color, bool interactive = false)
        {
            Image image = MenuSkin.MakeImage(parent, name, null, color);
            image.raycastTarget = interactive;
            Place(image.rectTransform, x, y, w, h);
            return image.rectTransform;
        }

        private static Text Label(Transform parent, string name, Font font, string value, int size, Color color,
            float x, float y, float w, float h, bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text label = MenuSkin.MakeLabel(parent, name, font, size, color, alignment);
            label.text = value;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            Place(label.rectTransform, x, y, w, h);
            return label;
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }
    }
}
