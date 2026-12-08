using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RiftRail
{
    public sealed class ControlGuide : MonoBehaviour
    {
        private static readonly Vector2 CardSize = new Vector2(790f, 462f);
        private static readonly Color Tile = new Color(0.085f, 0.13f, 0.18f);
        private RunnerController runner;
        private Func<bool> canOpen;
        private GameObject runLauncher;
        private GameObject overlay;
        private RectTransform card;
        private Button closeButton;
        private Text closeLabel;
        private Text pausedLabel;
        private Text skillLabel;
        private Text skillDetail;
        private GameObject previousSelection;
        private float savedTimeScale;
        private bool savedAudioPause;
        private bool pausedRun;
        private InputAction toggleAction;
        private InputAction closeAction;

        public static ControlGuide Create(Canvas canvas, Font font, RunnerController runner, Func<bool> canOpen)
        {
            RectTransform root = MenuSkin.MakeRoot(canvas.transform, "Control Guide UI");
            MenuSkin.Stretch(root);
            var guide = root.gameObject.AddComponent<ControlGuide>();
            guide.runner = runner;
            guide.canOpen = canOpen;
            guide.Build(font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            return guide;
        }

        public void Open()
        {
            if (overlay.activeSelf || runner == null || !canOpen())
                return;

            runner.ControlsBlocked = true;
            pausedRun = runner.Phase == RunnerController.RunPhase.Running;
            if (pausedRun)
            {
                savedTimeScale = Time.timeScale;
                savedAudioPause = AudioListener.pause;
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }

            var profile = CharacterModels.Get(CharacterModels.ActiveId);
            skillLabel.text = profile.SkillNames[1];
            skillDetail.text = $"攒满 {RunnerCombat.EnergyCapacity} 枚电芯释放\n{profile.SkillNotes[1]}";
            pausedLabel.gameObject.SetActive(pausedRun);
            closeLabel.text = pausedRun ? "继续奔跑" : "关闭";
            previousSelection = EventSystem.current?.currentSelectedGameObject;
            runLauncher.SetActive(false);
            overlay.SetActive(true);
            FitCard();
            EventSystem.current?.SetSelectedGameObject(closeButton.gameObject);
        }

        private void Close()
        {
            if (overlay == null || !overlay.activeSelf)
                return;

            if (pausedRun)
            {
                Time.timeScale = savedTimeScale;
                AudioListener.pause = savedAudioPause;
                pausedRun = false;
            }
            if (runner != null)
                runner.ControlsBlocked = false;

            overlay.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy
                ? previousSelection : null);
            previousSelection = null;
        }

        private void OnEnable()
        {
            if (toggleAction == null)
            {
                toggleAction = new InputAction("Open or close control guide", InputActionType.Button, "<Keyboard>/f1");
                closeAction = new InputAction("Close control guide", InputActionType.Button, "<Keyboard>/escape");
                toggleAction.performed += ToggleFromInput;
                closeAction.performed += CloseFromInput;
            }
            toggleAction.Enable();
            closeAction.Enable();
        }

        private void OnDisable()
        {
            toggleAction?.Disable();
            closeAction?.Disable();
            Close();
        }

        private void OnDestroy()
        {
            toggleAction?.Dispose();
            closeAction?.Dispose();
        }

        private void ToggleFromInput(InputAction.CallbackContext _)
        {
            if (overlay.activeSelf)
                Close();
            else
                Open();
        }

        private void CloseFromInput(InputAction.CallbackContext _) => Close();
        private void OnRectTransformDimensionsChange() => FitCard();

        private void FitCard()
        {
            if (card == null)
                return;
            Vector2 available = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(1f, Mathf.Min(available.x / (CardSize.x + 40f), available.y / (CardSize.y + 36f)));
            if (scale > 0f)
                card.localScale = Vector3.one * scale;
        }

        private void Update()
        {
            runLauncher.SetActive(!overlay.activeSelf && runner != null && runner.Phase == RunnerController.RunPhase.Running);
        }

        public static RectTransform BuildLauncher(Transform parent, Font font, Action open)
        {
            Image button = MenuSkin.MakeImage(parent, "Open Control Guide", null, MenuSkin.PanelFill);
            Text label = MenuSkin.MakeLabel(button.transform, "Label", font, 15, MenuSkin.Ink, TextAnchor.MiddleCenter);
            MenuSkin.Stretch(label.rectTransform);
            label.text = "F1   操作速查";
            AddButton(button, open);
            return button.rectTransform;
        }

        private void Build(Font font)
        {
            var launcher = BuildLauncher(transform, font, Open);
            Place(launcher, 20f, 108f, 134f, 34f);
            runLauncher = launcher.gameObject;
            runLauncher.SetActive(false);

            var scrim = MenuSkin.MakeImage(transform, "Control Guide", null, new Color(0.015f, 0.025f, 0.045f, 0.79f));
            MenuSkin.Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;
            overlay = scrim.gameObject;
            var surface = MenuSkin.MakeImage(scrim.transform, "Reference Card", null, new Color(0.055f, 0.08f, 0.12f));
            card = surface.rectTransform;
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = CardSize;
            card.anchoredPosition = Vector2.zero;
            Label(card, font, "Heading", "操作速查", 30, MenuSkin.Ink, 24f, 18f, 300f, 44f);
            pausedLabel = Label(card, font, "Paused", "游戏已暂停", 17, MenuSkin.Amber, 551f, 25f, 213f, 32f, TextAnchor.MiddleRight);

            Row(font, 0, 0, "空格 / Shift", "跳跃 / 二段跳", "空中再按一次可二段跳");
            Row(font, 0, 1, "S / ↓", "翻滚 / 下翻", "地面翻滚，绳上翻到下侧\n空中按 S 快速下落");
            Row(font, 0, 2, "W / ↑", "绳索上翻", "绳下翻回上侧\n空中靠近绳索时，按 S 再按 W 挂绳");
            Row(font, 1, 0, "J", "回旋刃", "打落飞镖或命中守卫弱点");
            (skillLabel, skillDetail) = Row(font, 1, 1, "K", "", "");
            Row(font, 1, 2, "A / D", "奖励飞行", "左右走动，长按空格上升\n松开空格下降");

            Label(card, font, "Menu Shortcuts", "Enter 开始奔跑     R 重开", 14, MenuSkin.Muted, 24f, 401f, 370f, 39f);
            var close = MenuSkin.MakeImage(card, "Close Guide", null, MenuSkin.Amber);
            Place(close.rectTransform, 552f, 401f, 213f, 39f);
            closeLabel = Label(close.transform, font, "Label", "", 17, MenuSkin.PanelFill, 10f, 0f, 124f, 39f, TextAnchor.MiddleCenter);
            Label(close.transform, font, "Shortcut", "Esc", 13, MenuSkin.PanelFill, 153f, 0f, 46f, 39f, TextAnchor.MiddleRight);
            closeButton = AddButton(close, Close);
            overlay.SetActive(false);
        }

        private (Text Title, Text Detail) Row(Font font, int column, int row, string keys, string title, string detail)
        {
            var tile = MenuSkin.MakeImage(card, title.Length > 0 ? title : "角色技能", null, Tile);
            Place(tile.rectTransform, 24f + column * 375f, 82f + row * 101f, 366f, 90f);
            Label(tile.transform, font, "Keys", keys, 16, MenuSkin.Amber, 12f, 11f, 115f, 29f);
            Text heading = Label(tile.transform, font, "Title", title, 18, MenuSkin.Ink, 126f, 10f, 226f, 27f);
            Text description = Label(tile.transform, font, "Detail", detail, 14, MenuSkin.Muted, 126f, 35f, 229f, 45f);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            return (heading, description);
        }

        private static Button AddButton(Image image, Action action)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            return button;
        }

        private static Text Label(Transform parent, Font font, string name, string value, int size, Color color,
            float x, float y, float width, float height, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text text = MenuSkin.MakeLabel(parent, name, font, size, color, alignment);
            text.text = value;
            Place(text.rectTransform, x, y, width, height);
            return text;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
