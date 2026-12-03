using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    [ExecuteAlways]
    public sealed class RunnerHud : MonoBehaviour
    {
        [SerializeField] private RunnerController runner;
        [SerializeField] private EndlessTrack endlessTrack;
        [SerializeField] private Text distanceLabel;
        [SerializeField] private RunnerCombat combat;
        [SerializeField] private Text combatLabel;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailLabel;
        [SerializeField] private Text actionLabel;

        [SerializeField] private RailBossEncounter encounter;
        [SerializeField] private Text scoreLabel;
        [SerializeField] private GameObject encounterPanel;
        [SerializeField] private Text encounterLabel;
        [SerializeField] private GameObject healthBar;
        [SerializeField] private RectTransform healthFill;

        private Text breakdownLabel;
        private Text healthLabel;
        private Image bladeButton, pulseButton;
        private Text bladeCooldownText, pulseCooldownText;
        private static Sprite circleSprite;
        private int shownHealth = -1;
        private TitleScreen titleScreen;
        private TitleScreen editorPreview;
        private GameObject[] hudElements;
        private bool hudVisible = true;
        private static Font chineseFont;
        private long shownScore = -1L;
        private int shownDistance = -1;
        private int shownEnergy = -1;
        private int shownCooldown = -1;
        private RunnerController.RunPhase? shownPhase;

        private RectTransform hudLayout;
        private Canvas hudCanvas;
        private Text distanceValue;
        private Text scoreValue;
        private Image[] lifePips = new Image[0];
        private GameObject hintPill;
        private RectTransform hintRect;
        private Text hintKey;
        private Text hintText;
        private Text bladeStatus;
        private Text pulseStatus;
        private Text pulseCount;
        private Image[] pulseSegments = new Image[0];
        private string shownHintKey;
        private string shownHintText;
        private ShowcaseStage showcase;
        private ResultScreen resultScreen;
        private Image fadeOverlay;
        private bool transitioning;

        private void Awake()
        {
            if (!Application.isPlaying)
            {
                BuildEditorPreview();
                return;
            }

            ApplyChineseFont();
            RunnerScreenFlash.Create(GetComponentInParent<Canvas>());
            if (detailLabel == null)
                return;

            BuildRuntimeHud();

            GameObject clone = Instantiate(detailLabel.gameObject, detailLabel.transform.parent);
            clone.name = "Score Breakdown";
            breakdownLabel = clone.GetComponent<Text>();
            var rect = clone.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(0f, -147f);
            rect.sizeDelta = new Vector2(566f, 46f);
            breakdownLabel.font = detailLabel.font;
            breakdownLabel.fontSize = 14;
            breakdownLabel.color = new Color(0.58f, 0.90f, 0.94f);
            breakdownLabel.text = string.Empty;
            breakdownLabel.raycastTarget = false;
            clone.SetActive(false);

            var elements = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in transform)
                elements.Add(child.gameObject);
            hudElements = elements.ToArray();
            HideLegacyHud();

            if (distanceLabel != null && healthLabel == null)
            {
                GameObject healthClone = Instantiate(distanceLabel.gameObject, distanceLabel.transform.parent);
                healthClone.name = "Health";
                healthLabel = healthClone.GetComponent<Text>();
                var healthRect = (RectTransform)healthClone.transform;
                var distanceRect = (RectTransform)distanceLabel.transform;
                healthRect.anchoredPosition = distanceRect.anchoredPosition + new Vector2(0f, -26f);
                healthLabel.fontSize = 16;
                healthLabel.color = new Color(1f, 0.45f, 0.38f);
                healthLabel.raycastTarget = false;
            }

            // 照原作把分数放右上、Boss 血条放顶部居中并染绿。
            if (scoreLabel != null)
            {
                var scoreRect = (RectTransform)scoreLabel.transform;
                scoreRect.anchorMin = new Vector2(1f, 1f);
                scoreRect.anchorMax = new Vector2(1f, 1f);
                scoreRect.pivot = new Vector2(1f, 1f);
                scoreRect.anchoredPosition = new Vector2(-40f, -24f);
                scoreLabel.alignment = TextAnchor.UpperRight;
            }

            if (healthFill != null)
                healthFill.GetComponent<Image>().color = new Color(0.55f, 0.95f, 0.45f);

            if (healthBar != null)
            {
                var barRect = (RectTransform)healthBar.transform;
                barRect.anchorMin = new Vector2(0.5f, 1f);
                barRect.anchorMax = new Vector2(0.5f, 1f);
                barRect.pivot = new Vector2(0.5f, 1f);
                barRect.anchoredPosition = new Vector2(0f, -28f);
            }

            StyleEncounterPanel();

            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                RunnerVisual visual = runner != null ? runner.GetComponentInChildren<RunnerVisual>(true) : null;
                showcase = ShowcaseStage.Create(visual != null ? visual.transform : null);
                titleScreen = TitleScreen.Create(canvas, chineseFont, showcase, StartFromMenu);
                resultScreen = ResultScreen.Create(canvas, chineseFont, showcase, RestartFromMenu);
                BuildFade(canvas);
            }
        }

        private static void ApplyChineseFont()
        {
            if (Application.isBatchMode)
                return;

            if (chineseFont == null)
            {
                string[] installed = Font.GetOSInstalledFontNames();
                string chosen = null;
                string[] preferred =
                {
                    "Microsoft YaHei", "微软雅黑", "SimHei", "黑体",
                    "Noto Sans CJK SC", "Source Han Sans SC", "SimSun", "宋体"
                };
                foreach (string candidate in preferred)
                {
                    foreach (string name in installed)
                    {
                        if (name.Equals(candidate, System.StringComparison.OrdinalIgnoreCase)
                            || name.IndexOf(candidate, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            chosen = name;
                            break;
                        }
                    }
                    if (chosen != null)
                        break;
                }

                chineseFont = chosen != null
                    ? Font.CreateDynamicFontFromOSFont(chosen, 32)
                    : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            if (chineseFont == null)
                return;
            foreach (Text text in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                text.font = chineseFont;
        }

        private void BuildActionButtons(Transform parent)
        {
            if (bladeButton != null)
                return;

            bladeButton = MakeActionButton(parent, "Blade Button", new Vector2(-196f, 104f), "J",
                out bladeCooldownText);
            pulseButton = MakeActionButton(parent, "Pulse Button", new Vector2(-96f, 104f), "K",
                out pulseCooldownText);
        }

        private Image MakeActionButton(Transform parent, string name, Vector2 offset, string letter,
            out Text cooldownText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(80f, 80f);

            var image = go.GetComponent<Image>();
            image.sprite = CircleSprite();
            image.color = new Color(0.06f, 0.07f, 0.09f, 0.78f);
            image.raycastTarget = false;

            var letterText = new GameObject("Letter", typeof(RectTransform), typeof(Text));
            letterText.transform.SetParent(go.transform, false);
            var letterRect = (RectTransform)letterText.transform;
            letterRect.anchorMin = letterRect.anchorMax = new Vector2(0.5f, 0.5f);
            letterRect.anchoredPosition = new Vector2(0f, 6f);
            letterRect.sizeDelta = new Vector2(70f, 50f);
            var letterLabel = letterText.GetComponent<Text>();
            letterLabel.text = letter;
            letterLabel.font = chineseFont != null ? chineseFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            letterLabel.fontSize = 30;
            letterLabel.alignment = TextAnchor.MiddleCenter;
            letterLabel.color = new Color(0.96f, 0.97f, 1f);
            letterLabel.raycastTarget = false;

            var sub = new GameObject("Cooldown", typeof(RectTransform), typeof(Text));
            sub.transform.SetParent(go.transform, false);
            var subRect = (RectTransform)sub.transform;
            subRect.anchorMin = subRect.anchorMax = new Vector2(0.5f, 0.5f);
            subRect.anchoredPosition = new Vector2(0f, -24f);
            subRect.sizeDelta = new Vector2(76f, 24f);
            cooldownText = sub.GetComponent<Text>();
            cooldownText.text = "就绪";
            cooldownText.font = letterLabel.font;
            cooldownText.fontSize = 13;
            cooldownText.alignment = TextAnchor.MiddleCenter;
            cooldownText.color = new Color(0.62f, 0.92f, 0.72f);
            cooldownText.raycastTarget = false;
            return image;
        }

        private static Sprite CircleSprite()
        {
            if (circleSprite != null)
                return circleSprite;

            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = 1f - Mathf.SmoothStep(0.86f, 0.98f, d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            circleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            return circleSprite;
        }

        private static void UseRect(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>按附图 A 搭一套新 HUD：左上距离+生命、右上得分、右下两张技能卡、场景提示条。</summary>
        private void BuildRuntimeHud()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
                return;

            hudCanvas = canvas;
            Font font = chineseFont != null ? chineseFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            hudLayout = HudSkin.Root(transform, "HUD Layout");
            hudLayout.anchorMin = Vector2.zero;
            hudLayout.anchorMax = Vector2.one;
            hudLayout.offsetMin = Vector2.zero;
            hudLayout.offsetMax = Vector2.zero;

            // ---- 左上：距离 / 生命 ----
            Image distancePanel = HudSkin.Box(hudLayout, "Distance Panel", null, HudSkin.Charcoal);
            UseRect(distancePanel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f), new Vector2(250f, 80f));

            Text distanceCaption = HudSkin.Label(distancePanel.transform, "Caption", font, 14, HudSkin.Muted);
            UseRect(distanceCaption.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -10f), new Vector2(70f, 18f));
            distanceCaption.text = "距离";

            Image divider = HudSkin.Box(distancePanel.transform, "Divider", null, new Color(1f, 1f, 1f, 0.16f));
            UseRect(divider.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                new Vector2(96f, -40f), new Vector2(1.4f, 48f));

            distanceValue = HudSkin.Label(distancePanel.transform, "Distance Value", font, 38, HudSkin.Cream);
            distanceValue.fontStyle = FontStyle.Bold;
            UseRect(distanceValue.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(108f, -20f), new Vector2(100f, 50f));

            Text distanceUnit = HudSkin.Label(distancePanel.transform, "Unit", font, 15, HudSkin.Muted);
            UseRect(distanceUnit.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(182f, -46f), new Vector2(36f, 22f));
            distanceUnit.text = "米";

            lifePips = new Image[3];
            for (int i = 0; i < lifePips.Length; i++)
            {
                Image pip = HudSkin.Box(distancePanel.transform, "Life " + (i + 1), HudSkin.Dot(), HudSkin.Amber);
                UseRect(pip.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(25f + i * 19f, -60f), new Vector2(12f, 12f));
                lifePips[i] = pip;
            }

            // ---- 右上：得分 ----
            Image scorePanel = HudSkin.Box(hudLayout, "Score Panel", null, HudSkin.Charcoal);
            UseRect(scorePanel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -18f), new Vector2(272f, 62f));

            Text scoreCaption = HudSkin.Label(scorePanel.transform, "Caption", font, 14, HudSkin.Muted);
            UseRect(scoreCaption.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -9f), new Vector2(60f, 18f));
            scoreCaption.text = "得分";

            Image scoreDivider = HudSkin.Box(scorePanel.transform, "Divider", null, new Color(1f, 1f, 1f, 0.16f));
            UseRect(scoreDivider.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                new Vector2(80f, -31f), new Vector2(1.4f, 42f));

            scoreValue = HudSkin.Label(scorePanel.transform, "Score Value", font, 34, HudSkin.Cream, TextAnchor.MiddleRight);
            scoreValue.fontStyle = FontStyle.Bold;
            scoreValue.text = "0";
            UseRect(scoreValue.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-16f, -31f), new Vector2(178f, 42f));

            // ---- 右下：两张技能卡 ----
            BuildSkillCard(hudLayout, font, "Blade Card", new Vector2(-24f - 214f - 12f, 22f), "J", "回旋刃",
                out bladeStatus, out _, out _);
            BuildSkillCard(hudLayout, font, "Pulse Card", new Vector2(-24f, 22f), "K", "脉冲",
                out pulseStatus, out _, out pulseSegments);
            pulseCount = pulseStatus;

            // ---- 场景提示条（默认不显示）----
            if (!SceneHintsEnabled)
                return;

            Image pill = HudSkin.Box(hudLayout, "Hint", HudSkin.Pill(), new Color(0.055f, 0.065f, 0.08f, 0.92f));
            hintPill = pill.gameObject;
            hintRect = pill.rectTransform;
            UseRect(hintRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 44f));

            Image keyBack = HudSkin.Box(pill.transform, "Key Back", HudSkin.Pill(), HudSkin.Amber);
            UseRect(keyBack.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 0f), new Vector2(58f, 30f));
            Image keyFace = HudSkin.Box(pill.transform, "Key Face", HudSkin.Pill(), new Color(0.07f, 0.08f, 0.095f, 1f));
            UseRect(keyFace.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 0f), new Vector2(54f, 26f));

            hintKey = HudSkin.Label(pill.transform, "Key", font, 15, HudSkin.Amber, TextAnchor.MiddleCenter);
            hintKey.fontStyle = FontStyle.Bold;
            UseRect(hintKey.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 0f), new Vector2(54f, 26f));

            hintText = HudSkin.Label(pill.transform, "Text", font, 17, HudSkin.Cream);
            UseRect(hintText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(82f, 0f), new Vector2(112f, 30f));

            hintPill.SetActive(false);
        }

        private static void BuildSkillCard(Transform parent, Font font, string name, Vector2 position, string key,
            string label, out Text status, out Text count, out Image[] segments)
        {
            status = null;
            count = null;
            segments = new Image[0];

            Image card = HudSkin.Box(parent, name, null, HudSkin.Charcoal);
            UseRect(card.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), position, new Vector2(214f, 74f));

            Image keyFace = HudSkin.Box(card.transform, "Key", HudSkin.KeyCap(), new Color(0.16f, 0.175f, 0.20f, 1f));
            UseRect(keyFace.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(34f, 0f), new Vector2(42f, 42f));

            Text letter = HudSkin.Label(keyFace.transform, "Letter", font, 22, HudSkin.Cream, TextAnchor.MiddleCenter);
            UseRect(letter.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f));
            letter.fontStyle = FontStyle.Bold;
            letter.text = key;

            Text title = HudSkin.Label(card.transform, "Title", font, 16, HudSkin.Cream);
            UseRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -9f), new Vector2(120f, 22f));
            title.text = label;

            status = HudSkin.Label(card.transform, "Status", font, 14, HudSkin.Amber);
            UseRect(status.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -34f), new Vector2(70f, 20f));
            status.text = "就绪";

            count = status;
            if (name != "Pulse Card")
                return;

            segments = new Image[6];
            for (int i = 0; i < segments.Length; i++)
            {
                Image segment = HudSkin.Box(count.transform.parent, "Energy " + (i + 1), null, HudSkin.Track);
                UseRect(segment.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(124f + i * 15f, -32f), new Vector2(10f, 8f));
                segments[i] = segment;
            }
        }

        /// <summary>旧 HUD 的文字和圆形技能键全部下线，只保留结果页、Boss 条和新布局。</summary>
        private static readonly Color SegmentOff = new Color(0.22f, 0.24f, 0.27f, 1f);

        /// <summary>场景里的操作提示条。默认关闭：跑图时不弹提示。</summary>
        private static readonly bool SceneHintsEnabled = false;

        /// <summary>Boss / 飞行提示沿用原面板，换成同一套炭灰切角样式并挪到顶部中央。</summary>
        private void StyleEncounterPanel()
        {
            if (encounterPanel == null)
                return;

            var rect = (RectTransform)encounterPanel.transform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -96f);
            rect.sizeDelta = new Vector2(430f, 54f);

            var background = encounterPanel.GetComponent<Image>();
            if (background != null)
            {
                background.sprite = null;
                background.type = Image.Type.Simple;
                background.color = HudSkin.Charcoal;
            }

            if (encounterLabel != null)
            {
                encounterLabel.color = HudSkin.Cream;
                encounterLabel.fontSize = 18;
                encounterLabel.alignment = TextAnchor.MiddleCenter;
                var labelRect = (RectTransform)encounterLabel.transform;
                labelRect.anchorMin = new Vector2(0.5f, 1f);
                labelRect.anchorMax = new Vector2(0.5f, 1f);
                labelRect.pivot = new Vector2(0.5f, 1f);
                labelRect.anchoredPosition = new Vector2(0f, -6f);
                labelRect.sizeDelta = new Vector2(410f, 26f);
            }

            if (healthBar != null)
            {
                var barRect = (RectTransform)healthBar.transform;
                barRect.anchorMin = new Vector2(0.5f, 1f);
                barRect.anchorMax = new Vector2(0.5f, 1f);
                barRect.pivot = new Vector2(0.5f, 1f);
                barRect.anchoredPosition = new Vector2(0f, -36f);
                barRect.sizeDelta = new Vector2(330f, 7f);
            }

            if (healthFill != null)
                healthFill.GetComponent<Image>().color = HudSkin.Amber;
        }

        /// <summary>菜单切换用的一层黑幕，放在画布最上层，淡入 → 切状态 → 淡出。</summary>
        private void BuildFade(Canvas canvas)
        {
            Image fade = MenuSkin.MakeImage(canvas.transform, "Menu Fade", null, new Color(0.02f, 0.03f, 0.05f, 0f));
            MenuSkin.Stretch(fade.rectTransform);
            fade.raycastTarget = false;
            fade.transform.SetAsLastSibling();
            fade.gameObject.SetActive(false);
            fadeOverlay = fade;
        }

        private void StartFromMenu()
        {
            BeginTransition(() =>
            {
                if (runner != null)
                    runner.ForceStart();
            });
        }

        private void RestartFromMenu()
        {
            BeginTransition(() =>
            {
                if (runner != null)
                    runner.Restart();
            });
        }

        public void BeginTransition(Action action)
        {
            if (transitioning || fadeOverlay == null)
            {
                action?.Invoke();
                return;
            }

            StartCoroutine(TransitionRoutine(action));
        }

        private IEnumerator TransitionRoutine(Action action)
        {
            transitioning = true;
            fadeOverlay.gameObject.SetActive(true);
            fadeOverlay.transform.SetAsLastSibling();
            yield return FadeTo(1f, 0.24f);
            action?.Invoke();
            yield return null;
            yield return FadeTo(0f, 0.38f);
            fadeOverlay.gameObject.SetActive(false);
            transitioning = false;
        }

        private IEnumerator FadeTo(float alpha, float duration)
        {
            Color color = fadeOverlay.color;
            float start = color.a;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                color.a = Mathf.Lerp(start, alpha, Mathf.Clamp01(elapsed / duration));
                fadeOverlay.color = color;
                yield return null;
            }

            color.a = alpha;
            fadeOverlay.color = color;
        }

        private void HideLegacyHud()
        {
            foreach (Transform child in transform)
            {
                if (child == null || child == hudLayout)
                    continue;
                if (resultPanel != null && child.gameObject == resultPanel)
                    continue;
                if (encounterPanel != null && child.gameObject == encounterPanel)
                    continue;
                child.gameObject.SetActive(false);
            }

            if (bladeButton != null)
                bladeButton.gameObject.SetActive(false);
            if (pulseButton != null)
                pulseButton.gameObject.SetActive(false);
        }

        private void UpdateStatusHud()
        {
            if (runner == null || distanceValue == null)
                return;

            int distance = runner.Distance;
            if (distance != shownDistance)
            {
                shownDistance = distance;
                distanceValue.text = distance.ToString("000");
            }

            int health = runner.Health;
            if (health == shownHealth)
                return;

            shownHealth = health;
            int max = Mathf.Max(1, runner.MaxHealth);
            for (int i = 0; i < lifePips.Length; i++)
            {
                bool exists = i < max;
                lifePips[i].gameObject.SetActive(exists);
                if (!exists)
                    continue;

                bool alive = i < health;
                lifePips[i].sprite = alive ? HudSkin.Dot() : HudSkin.Ring();
                lifePips[i].color = alive ? HudSkin.Amber : new Color(0.95f, 0.71f, 0.26f, 0.6f);
            }
        }

        private void UpdateScoreHud()
        {
            if (encounter == null || scoreValue == null)
                return;

            long score = encounter.Score;
            if (score == shownScore && scoreValue.text.Length > 0)
                return;

            shownScore = score;
            scoreValue.text = score.ToString("N0");
        }

        /// <summary>按当前路段/绳侧选一条提示，贴在障碍正上方的空白处。</summary>
        private void UpdateHintPill()
        {
            if (hintPill == null)
                return;

            string key = null;
            string label = null;
            float worldX = float.NaN;
            float worldY = 2.4f;

            bool gameplay = runner != null && runner.Phase == RunnerController.RunPhase.Running
                && encounter != null && !encounter.Incoming
                && (encounter.State == RailBossEncounter.EncounterState.Waiting
                    || encounter.State == RailBossEncounter.EncounterState.Resumed);

            if (gameplay && runner.IsOnRope)
            {
                if (runner.RopeUnderBlend > 0.5f)
                {
                    key = "W";
                    label = "翻回绳上";
                    worldX = runner.TrackX + 2.2f;
                    worldY = 2.6f;
                }
                else
                {
                    key = "S";
                    label = "翻到绳下";
                    worldX = runner.TrackX + 2.6f;
                    worldY = 2.6f;
                }
            }
            else if (gameplay && endlessTrack != null
                && endlessTrack.TryGetSegmentAt(runner.TrackX, out EndlessTrack.Segment segment, out float localX))
            {
                float startX = runner.TrackX - localX;
                switch (segment)
                {
                    case EndlessTrack.Segment.Gap:
                    case EndlessTrack.Segment.GapPickup:
                        if (localX > 1.5f && localX < 10.2f)
                        {
                            key = "空格";
                            label = "跳过断轨";
                            worldX = startX + 11.25f;
                        }
                        break;
                    case EndlessTrack.Segment.HangingSpikes:
                        if (localX > 3.5f && localX < 10.4f)
                        {
                            key = "S";
                            label = "滑过悬刺";
                            worldX = startX + 12f;
                        }
                        break;
                    case EndlessTrack.Segment.Combo:
                        if (localX < 5.2f)
                        {
                            key = "空格";
                            label = "跳过地刺";
                            worldX = startX + 7f;
                        }
                        else if (localX > 12.4f && localX < 19.5f)
                        {
                            key = "S";
                            label = "滑过悬刺";
                            worldX = startX + 17f;
                        }
                        break;
                    case EndlessTrack.Segment.Rope:
                        if (localX > 0.3f && localX < 3.6f)
                        {
                            key = "空格";
                            label = "跳上绳索";
                            worldX = startX + 3f;
                        }
                        break;
                }
            }

            bool show = key != null;
            hintPill.SetActive(show);
            if (!show)
            {
                shownHintKey = null;
                shownHintText = null;
                return;
            }

            if (key != shownHintKey || label != shownHintText)
            {
                shownHintKey = key;
                shownHintText = label;
                hintKey.text = key;
                hintText.text = label;
            }

            Camera view = Camera.main;
            if (view == null || hudCanvas == null || float.IsNaN(worldX))
                return;

            Vector3 screen = view.WorldToScreenPoint(new Vector3(worldX, worldY, 0f));
            var canvasRect = (RectTransform)hudCanvas.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local))
                return;

            float halfWidth = canvasRect.rect.width * 0.5f;
            float halfHeight = canvasRect.rect.height * 0.5f;
            float x = Mathf.Clamp(local.x, -halfWidth + 180f, halfWidth - 180f);
            float y = Mathf.Clamp(local.y + 40f, -halfHeight + 140f, halfHeight - 120f);
            hintRect.anchoredPosition = new Vector2(x, y);
        }

        private void UpdateCombat()
        {
            if (combat == null)
                return;

            int energy = combat.Energy;
            int cooldown = Mathf.CeilToInt(combat.WeaponCooldown * 10f);
            if (energy == shownEnergy && cooldown == shownCooldown)
                return;

            shownEnergy = energy;
            shownCooldown = cooldown;

            bool bladeReady = cooldown == 0;
            if (bladeStatus != null)
            {
                bladeStatus.text = bladeReady ? "就绪" : $"{cooldown / 10f:0.0}s";
                bladeStatus.color = bladeReady ? HudSkin.Amber : HudSkin.Muted;
            }

            bool pulseReady = energy >= RunnerCombat.EnergyCapacity;
            if (pulseStatus != null)
            {
                pulseStatus.text = pulseReady ? "就绪" : $"{energy}/{RunnerCombat.EnergyCapacity}";
                pulseStatus.color = pulseReady ? HudSkin.Amber : HudSkin.Cream;
            }

            for (int i = 0; i < pulseSegments.Length; i++)
                pulseSegments[i].color = i < energy ? HudSkin.Cyan : SegmentOff;
        }

        private void OnEnable()
        {
            if (Application.isPlaying)
                ClearEditorPreview();
        }

        private void UpdateEncounter()
        {
            if (encounter == null)
                return;

            bool incoming = encounter.Incoming;
            bool fighting = encounter.State == RailBossEncounter.EncounterState.Boss;
            bool flying = encounter.State == RailBossEncounter.EncounterState.Flight;

            // 普通跑图的提示交给场景里的提示条，这里只管 Boss / 飞行的状态。
            encounterPanel.SetActive(incoming || fighting || flying);
            healthBar.SetActive(fighting);
            if (incoming)
            {
                encounterLabel.text =
                    $"前方向导守卫   {encounter.BossIndex + 1}/{encounter.BossCount}   /   <color=#F2B243>准备跳跃</color>";
            }
            else if (fighting)
            {
                healthFill.anchorMax = new Vector2(encounter.BossHealth / (float)encounter.BossMaxBars, 1f);
                string attack = encounter.AttacksLow ? "低扫" : "高扫";
                string action = encounter.AttacksLow ? "按 空格 跳跃" : "按 S 滑铲";
                if (encounter.IntroActive)
                    encounterLabel.text =
                        $"<color=#F2B243>{attack}来袭</color>   /   {action}";
                else if (encounter.WeakPointOpen)
                    encounterLabel.text =
                        "<color=#5CD9E0>弱点开启</color>   /   J  回旋刃";
                else if (encounter.WarningRemaining > 0f)
                    encounterLabel.text =
                        $"<color=#F2B243>{attack}</color>   {encounter.WarningRemaining:0.0} 秒   /   {action}";
                else
                    encounterLabel.text =
                        $"<color=#F2B243>{attack}</color>   /   {action}";
            }
            else if (flying)
            {
                encounterLabel.text =
                    $"奖励飞行   {encounter.FlightScore / 30}/6   /   按住空格";
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            UpdateCombat();
            UpdateEncounter();
            UpdateStatusHud();
            UpdateScoreHud();
            if (SceneHintsEnabled)
                UpdateHintPill();
            int distance = runner.Distance;

            var phase = runner.Phase;

            bool atTitle = phase == RunnerController.RunPhase.Ready;
            bool atResult = phase == RunnerController.RunPhase.Failed || phase == RunnerController.RunPhase.Complete;
            int best = endlessTrack != null ? endlessTrack.BestDistance : 0;

            if (titleScreen != null)
            {
                titleScreen.SetVisible(atTitle);
                if (atTitle)
                    titleScreen.SetBest(best);
            }

            if (resultScreen != null)
            {
                resultScreen.SetVisible(atResult);
                if (atResult)
                    resultScreen.SetData(encounter != null ? encounter.Score : 0, distance, best);
            }

            SetHudVisible(!atTitle && !atResult);
            if (resultPanel != null && resultPanel.activeSelf)
                resultPanel.SetActive(false);

            if (phase == shownPhase)
                return;

            shownPhase = phase;
            switch (phase)
            {
                case RunnerController.RunPhase.Ready:
                    titleLabel.text = "裂隙轨道协议";
                    detailLabel.text = endlessTrack == null
                        ? "跳过断轨，滑过悬刺。"
                        : $"无尽轨道   /   最佳 {endlessTrack.BestDistance} 米";
                    actionLabel.text = "回车   开始奔跑";
                    break;

                case RunnerController.RunPhase.Complete:
                    titleLabel.text = "奔跑完成";
                    detailLabel.text = $"轨道已贯通   /   {distance} 米";
                    actionLabel.text = "R   重新开始";
                    break;

                case RunnerController.RunPhase.Failed:
                    titleLabel.text = "本次结束";
                    detailLabel.text = endlessTrack == null
                        ? $"{runner.Failure}   /   {distance} 米"
                        : $"{runner.Failure}   /   {distance} 米   /   最佳 {endlessTrack.BestDistance} 米";
                    if (encounter != null)
                        titleLabel.text = $"本次结束   /   {encounter.Score:N0} 分";
                    actionLabel.text = "R   重新开始";
                    break;
            }

            UpdateBreakdown(phase, distance);
        }

        /// <summary>
        /// 编辑器里也显示开始界面：不透明底板 + 同样的排版，对象标 DontSave，不写进场景。
        /// 进 Play 时由 Update 清掉，交给运行时那份。
        /// </summary>
        private void BuildEditorPreview()
        {
            if (editorPreview != null)
                return;

            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
                return;

            Text sample = GetComponentInChildren<Text>(true);
            editorPreview = TitleScreen.Create(canvas, sample != null ? sample.font : null, null, null);
            editorPreview.name = "Title Screen Preview";
            MarkTransient(editorPreview.gameObject);
            editorPreview.SetBest(PlayerPrefs.GetInt("RiftRail.Endless.BestDistance"));
        }

        private void ClearEditorPreview()
        {
            if (editorPreview == null)
                return;

            if (Application.isPlaying)
                Destroy(editorPreview.gameObject);
            else
                DestroyImmediate(editorPreview.gameObject);
            editorPreview = null;
        }

        private static void MarkTransient(GameObject root)
        {
            root.hideFlags = HideFlags.DontSave;
            foreach (Transform child in root.transform)
                MarkTransient(child.gameObject);
        }

        private void OnDestroy() => ClearEditorPreview();

        private void SetHudVisible(bool visible)
        {
            if (hudElements == null || hudVisible == visible)
                return;

            hudVisible = visible;
            if (hudLayout != null)
                hudLayout.gameObject.SetActive(visible);


        }

        private void UpdateBreakdown(RunnerController.RunPhase phase, int distance)
        {
            if (breakdownLabel == null || encounter == null)
                return;

            long distanceScore = encounter.DistanceScore;
            int courseScore = encounter.DamageScore + encounter.HealthScore + encounter.KillScore + encounter.TimeScore + encounter.FlightScore;
            int pickupScore = encounter.PickupScore;
            bool show = (distanceScore > 0 || courseScore > 0 || pickupScore > 0)
                && (phase == RunnerController.RunPhase.Failed || phase == RunnerController.RunPhase.Complete);
            breakdownLabel.gameObject.SetActive(show);
            if (!show)
                return;

            string coins = pickupScore > 0 ? $"   忍币 {pickupScore:N0}" : string.Empty;
            if (encounter.MobScore > 0)
                coins += $"   杀怪 {encounter.MobScore:N0}";
            breakdownLabel.text =
                $"竞技场 {encounter.ArenaScore:N0}   距离 {distanceScore:N0}{coins}\n" +
                $"自创段   伤害 {encounter.DamageScore}   换血 {encounter.HealthScore}   击破 {encounter.KillScore}   时间 {encounter.TimeScore}   飞行 {encounter.FlightScore}";
        }
    }
}