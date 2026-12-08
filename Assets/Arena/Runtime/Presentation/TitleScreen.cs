using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RiftRail
{
    public sealed class TitleScreen : MonoBehaviour
    {
        private static readonly Vector2 LayoutSize = new Vector2(1120f, 620f);
        private static readonly Color Tile = new Color(0.08f, 0.13f, 0.18f);
        private static readonly Color Rule = new Color(0.28f, 0.41f, 0.49f, 0.54f);

        private Font font;
        private ShowcaseStage stage;
        private Action onStart;
        private Action onGuide;
        private string activeId;
        private RectTransform layout;
        private RectTransform portrait;
        private Image portraitTint;
        private Image accent;
        private Text nameLabel;
        private Text taglineLabel;
        private Text bestDistance;
        private Text bestScore;
        private readonly Text[] statValues = new Text[3];
        private readonly Image[] skillKeys = new Image[2];
        private readonly Text[] skillLetters = new Text[2];
        private readonly Text[] skillNames = new Text[2];
        private readonly Text[] skillNotes = new Text[2];
        private readonly Image[] rosterFrames = new Image[3];
        private readonly Image[] rosterStripes = new Image[3];
        private readonly Text[] rosterSelections = new Text[3];
        private int shownBestDistance = -1;
        private long shownBestScore = -1;
        private bool dragging;

        public static TitleScreen Create(Canvas canvas, Font font, ShowcaseStage stage, Action onStart, Action onGuide = null)
        {
            var root = new GameObject("Title Screen", typeof(RectTransform));
            root.layer = canvas.gameObject.layer;
            root.transform.SetParent(canvas.transform, false);
            MenuSkin.Stretch((RectTransform)root.transform);

            var screen = root.AddComponent<TitleScreen>();
            screen.activeId = CharacterModels.ActiveId;
            screen.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            screen.stage = stage;
            screen.onStart = onStart;
            screen.onGuide = onGuide;
            screen.Build();
            return screen;
        }

        public void SetBest(int metres, long score)
        {
            if (shownBestDistance != metres)
            {
                shownBestDistance = metres;
                bestDistance.text = metres > 0 ? $"{metres:N0} 米" : "—";
            }
            if (shownBestScore != score)
            {
                shownBestScore = score;
                bestScore.text = score > 0 ? score.ToString("N0") : "—";
            }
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

        private void Build()
        {
            Image backdrop = MenuSkin.MakeImage(transform, "Backdrop", MenuSkin.Gradient(), new Color(0.67f, 0.76f, 0.82f));
            MenuSkin.Stretch(backdrop.rectTransform);
            Image mountains = MenuSkin.MakeImage(transform, "Mountains", MenuSkin.Mountains(), new Color(0.10f, 0.16f, 0.21f, 0.58f));
            var range = mountains.rectTransform;
            range.anchorMin = Vector2.zero;
            range.anchorMax = Vector2.right;
            range.offsetMin = Vector2.zero;
            range.offsetMax = new Vector2(0f, 248f);
            Snowfall.Attach((RectTransform)transform);

            layout = MenuSkin.MakeRoot(transform, "Layout");
            layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(0.5f, 0.5f);
            layout.sizeDelta = LayoutSize;
            layout.anchoredPosition = Vector2.zero;

            Label(layout, "Title", "裂隙轨道协议", 40, MenuSkin.Ink, 0f, 1f, 480f, 53f, true);
            Label(layout, "Selection Heading", "选择角色", 19, MenuSkin.Ink, 820f, 13f,
                onGuide == null ? 300f : 148f, 38f, true, TextAnchor.MiddleRight);
            if (onGuide != null)
                Place(ControlGuide.BuildLauncher(layout, font, onGuide), 986f, 15f, 134f, 34f);
            Panel(layout, "Header Rule", Rule, 0f, 60f, 1120f, 1f);

            BuildPortrait();
            BuildCard();
            BuildRoster();
            BuildStartButton();
            SetBest(0, 0);
            Refresh();
            FitLayout();
        }

        private void BuildPortrait()
        {
            Image scene = Panel(layout, "Portrait Background", Tile, 0f, 83f, 592f, 447f);
            portraitTint = scene;
            Image backdrop = MenuSkin.MakeImage(scene.transform, "Portrait Bay", MenuSkin.PortraitBay(), Color.white);
            MenuSkin.Stretch(backdrop.rectTransform);
            Image shadow = MenuSkin.MakeImage(scene.transform, "Character Shadow", MenuSkin.Shadow(), new Color(1f, 1f, 1f, 0.86f));
            Place(shadow.rectTransform, 174f, 360f, 244f, 63f);

            portrait = MenuSkin.MakeRoot(scene.transform, "Character");
            Place(portrait, 128f, 5f, 336f, 420f);
            if (stage != null)
            {
                var raw = portrait.gameObject.AddComponent<RawImage>();
                raw.texture = stage.Texture;
                raw.raycastTarget = false;
                Label(scene.transform, "Rotate Hint", "拖动旋转角色", 14, MenuSkin.Muted, 390f, 407f, 180f, 24f,
                    alignment: TextAnchor.MiddleRight);
            }
        }

        private void BuildCard()
        {
            Transform card = Panel(layout, "Card", MenuSkin.PanelFill, 612f, 83f, 508f, 447f).transform;
            accent = Panel(card, "Character Accent", MenuSkin.Amber, 24f, 24f, 4f, 42f);
            nameLabel = Label(card, "Name", "", 35, MenuSkin.Ink, 39f, 13f, 437f, 45f, true);
            taglineLabel = Label(card, "Tagline", "", 16, MenuSkin.Muted, 40f, 57f, 436f, 24f);

            string[] captions = { "攻击力", "生命值", "得分加成" };
            for (int i = 0; i < captions.Length; i++)
            {
                Transform stat = Panel(card, "Stat " + i, Tile, 24f + i * 156f, 101f, 148f, 68f).transform;
                Label(stat, "Caption", captions[i], 14, MenuSkin.Muted, 12f, 7f, 124f, 22f);
                statValues[i] = Label(stat, "Value", "", 24, MenuSkin.Ink, 12f, 26f, 124f, 34f, true);
            }

            Label(card, "Skill Heading", "技能", 18, MenuSkin.Ink, 24f, 185f, 160f, 25f, true);
            for (int i = 0; i < skillKeys.Length; i++)
            {
                Transform row = Panel(card, "Skill " + i, Tile, 24f, 217f + i * 61f, 460f, 54f).transform;
                skillKeys[i] = MenuSkin.MakeImage(row, "Key", HudSkin.KeyCap(), MenuSkin.Amber);
                Place(skillKeys[i].rectTransform, 11f, 11f, 32f, 32f);
                skillLetters[i] = Label(skillKeys[i].transform, "Letter", "", 16, MenuSkin.PanelFill, 0f, 0f, 32f, 32f, true,
                    TextAnchor.MiddleCenter);
                skillNames[i] = Label(row, "Name", "", 17, MenuSkin.Ink, 55f, 5f, 391f, 22f, true);
                skillNotes[i] = Label(row, "Note", "", 14, MenuSkin.Muted, 55f, 28f, 391f, 21f);
            }

            Panel(card, "Record Rule", Rule, 24f, 353f, 460f, 1f);
            Label(card, "Distance Caption", "最佳距离", 14, MenuSkin.Muted, 24f, 367f, 216f, 22f);
            Label(card, "Score Caption", "最佳分数", 14, MenuSkin.Muted, 259f, 367f, 225f, 22f);
            bestDistance = Label(card, "Best Distance", "", 23, MenuSkin.Ink, 24f, 391f, 216f, 33f, true);
            bestScore = Label(card, "Best Score", "", 23, MenuSkin.Ink, 259f, 391f, 225f, 33f, true);
            bestScore.resizeTextForBestFit = true;
            bestScore.resizeTextMinSize = 14;
            bestScore.resizeTextMaxSize = 23;
        }

        private void BuildRoster()
        {
            for (int i = 0; i < CharacterModels.Ids.Length; i++)
            {
                string id = CharacterModels.Ids[i];
                var profile = CharacterModels.Get(id);
                Image slot = Panel(layout, "Slot " + id, Tile, i * 200f, 552f, 192f, 68f);
                rosterFrames[i] = slot;
                rosterStripes[i] = Panel(slot.transform, "Selection Accent", profile.Accent, 0f, 0f, 192f, 3f);
                Label(slot.transform, "Name", profile.Name, 23, MenuSkin.Ink, 14f, 8f, 68f, 30f, true);
                Label(slot.transform, "Role", profile.Tagline.Split('/')[1].Trim(), 13, MenuSkin.Muted, 14f, 39f, 140f, 21f);
                rosterSelections[i] = Label(slot.transform, "Selected", "已选", 13, profile.Accent, 119f, 13f, 57f, 25f,
                    alignment: TextAnchor.MiddleRight);
                MakeButton(slot, () => SelectCharacter(id));
            }
        }

        private void BuildStartButton()
        {
            Image start = Panel(layout, "Start", MenuSkin.Amber, 612f, 552f, 508f, 68f);
            Label(start.transform, "Label", "开始奔跑", 24, MenuSkin.PanelFill, 0f, 0f, 508f, 68f, true, TextAnchor.MiddleCenter);
            MakeButton(start, () => onStart?.Invoke());
        }

        private static void MakeButton(Image image, Action action)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.96f, 0.83f);
            colors.pressedColor = new Color(0.78f, 0.74f, 0.66f);
            button.colors = colors;
            button.onClick.AddListener(() => action());
        }

        private void SelectCharacter(string id)
        {
            activeId = id;
            CharacterModels.SetActive(id);
            stage?.SetCharacter(id);
            Refresh();
        }

        private void Refresh()
        {
            var profile = CharacterModels.Get(activeId);
            nameLabel.text = profile.Name;
            taglineLabel.text = profile.Tagline;
            accent.color = profile.Accent;
            portraitTint.color = Color.Lerp(new Color(0.38f, 0.53f, 0.62f), profile.Accent, 0.30f);
            statValues[0].text = profile.Attack.ToString("N0");
            statValues[1].text = profile.Health.ToString("N0");
            statValues[2].text = profile.ScoreBonus + "%";

            for (int i = 0; i < skillKeys.Length; i++)
            {
                skillKeys[i].color = profile.Accent;
                skillLetters[i].text = profile.SkillKeys[i];
                skillNames[i].text = profile.SkillNames[i];
                skillNotes[i].text = profile.SkillNotes[i];
            }
            for (int i = 0; i < rosterFrames.Length; i++)
            {
                bool selected = CharacterModels.Ids[i] == activeId;
                rosterFrames[i].color = selected ? Color.Lerp(Tile, profile.Accent, 0.20f) : Tile;
                rosterStripes[i].enabled = selected;
                rosterSelections[i].enabled = selected;
            }
        }

        private Image Panel(Transform parent, string name, Color color, float x, float y, float width, float height)
        {
            Image image = MenuSkin.MakeImage(parent, name, null, color);
            Place(image.rectTransform, x, y, width, height);
            return image;
        }

        private Text Label(Transform parent, string name, string value, int size, Color color, float x, float y, float width,
            float height, bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text label = MenuSkin.MakeLabel(parent, name, font, size, color, alignment);
            label.text = value;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            Place(label.rectTransform, x, y, width, height);
            return label;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
