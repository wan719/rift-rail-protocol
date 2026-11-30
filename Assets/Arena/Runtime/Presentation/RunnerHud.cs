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

            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                titleScreen = TitleScreen.Create(canvas, chineseFont);
                BuildActionButtons(canvas.transform);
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
            string blade = cooldown == 0 ? "就绪" : $"{cooldown / 10f:0.0} 秒";
            string pulse = energy == RunnerCombat.EnergyCapacity ? "就绪" : $"{energy}/{RunnerCombat.EnergyCapacity}";
            combatLabel.text = $"J  回旋刃 {blade}    /    K  脉冲 {pulse}";

            if (bladeCooldownText != null)
            {
                bladeCooldownText.text = cooldown == 0 ? "就绪" : $"{cooldown / 10f:0.0}s";
                bladeCooldownText.color = cooldown == 0
                    ? new Color(0.62f, 0.92f, 0.72f)
                    : new Color(0.95f, 0.72f, 0.35f);
            }

            if (pulseCooldownText != null)
            {
                bool ready = energy == RunnerCombat.EnergyCapacity;
                pulseCooldownText.text = ready ? "就绪" : $"{energy}/{RunnerCombat.EnergyCapacity}";
                pulseCooldownText.color = ready
                    ? new Color(0.62f, 0.92f, 0.72f)
                    : new Color(0.95f, 0.72f, 0.35f);
            }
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

            long score = encounter.Score;
            if (score != shownScore)
            {
                shownScore = score;
                scoreLabel.text = $"得分   {score:N0}";
            }

            bool incoming = encounter.Incoming;
            bool fighting = encounter.State == RailBossEncounter.EncounterState.Boss;
            bool flying = encounter.State == RailBossEncounter.EncounterState.Flight;

            string tutorial = null;
            if (!incoming && !fighting && !flying && runner != null && runner.Phase == RunnerController.RunPhase.Running)
            {
                int distance = runner.Distance;
                if (runner.IsOnRope)
                    tutorial = "绳索   /   <color=#FFB454>S 下绳，W/空格 跳下</color>";
                else if (distance >= 24 && distance < 38)
                    tutorial = "断轨   /   <color=#FFB454>按 空格 跳过</color>";
                else if (distance >= 48 && distance < 62)
                    tutorial = "地刺   /   <color=#FFB454>按 空格 跳过</color>";
                else if (distance >= 72 && distance < 84)
                    tutorial = "刺坑   /   <color=#FFB454>空格 跳过，跳上绳会自动吸附</color>";
                else if (distance >= 100 && distance < 116)
                    tutorial = "悬刺   /   <color=#FFB454>按 S 滑铲</color>";
                else if (distance >= 120 && distance < 136)
                    tutorial = "电芯   /   <color=#FFB454>拾取 6 枚充能 K 脉冲</color>";
            }

            encounterPanel.SetActive(incoming || fighting || flying || tutorial != null);
            healthBar.SetActive(fighting);
            if (tutorial != null)
            {
                encounterLabel.text = tutorial;
            }
            else if (incoming)
            {
                encounterLabel.text =
                    $"前方向导守卫   {encounter.BossIndex + 1}/{encounter.BossCount}   /   <color=#FFB454>准备跳跃</color>";
            }
            else if (fighting)
            {
                healthFill.anchorMax = new Vector2(encounter.BossHealth / (float)encounter.BossMaxBars, 1f);
                string attack = encounter.AttacksLow ? "低扫" : "高扫";
                string action = encounter.AttacksLow ? "按 空格 跳跃" : "按 S 滑铲";
                if (encounter.IntroActive)
                    encounterLabel.text =
                        $"<color=#FFB454>{attack}来袭</color>   /   {action}";
                else if (encounter.WeakPointOpen)
                    encounterLabel.text =
                        "<color=#8CFFB0>弱点开启</color>   /   J  回旋刃";
                else if (encounter.WarningRemaining > 0f)
                    encounterLabel.text =
                        $"<color=#FFB454>{attack}</color>   {encounter.WarningRemaining:0.0} 秒   /   {action}";
                else
                    encounterLabel.text =
                        $"<color=#FFB454>{attack}</color>   /   {action}";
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
            int distance = runner.Distance;
            if (distance != shownDistance)
            {
                shownDistance = distance;
                distanceLabel.text = $"距离   {distance:000} 米";
            }

            if (healthLabel != null)
            {
                int health = runner.Health;
                if (health != shownHealth)
                {
                    shownHealth = health;
                    int max = Mathf.Max(1, runner.MaxHealth);
                    var pips = new System.Text.StringBuilder("生命   ");
                    for (int i = 0; i < max; i++)
                        pips.Append(i < health ? "●" : "○").Append(' ');
                    healthLabel.text = pips.ToString().TrimEnd();
                }
            }

            var phase = runner.Phase;

            bool atTitle = phase == RunnerController.RunPhase.Ready;
            if (titleScreen != null)
            {
                titleScreen.SetVisible(atTitle);
                if (atTitle)
                    titleScreen.SetBest(endlessTrack != null ? endlessTrack.BestDistance : 0);
            }
            SetHudVisible(!atTitle);

            if (phase == shownPhase)
                return;

            shownPhase = phase;
            resultPanel.SetActive(phase != RunnerController.RunPhase.Running && !atTitle);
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
            editorPreview = TitleScreen.Create(canvas, sample != null ? sample.font : null, true);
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
            foreach (GameObject element in hudElements)
                if (element != null)
                    element.SetActive(visible);

            if (bladeButton != null)
                bladeButton.gameObject.SetActive(visible);
            if (pulseButton != null)
                pulseButton.gameObject.SetActive(visible);

            if (visible && resultPanel != null)
                resultPanel.SetActive(runner != null
                    && runner.Phase != RunnerController.RunPhase.Ready
                    && runner.Phase != RunnerController.RunPhase.Running);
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