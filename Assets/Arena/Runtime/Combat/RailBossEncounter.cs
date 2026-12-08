using System.Collections.Generic;
using RiftRail.Scoring;
using UnityEngine;

namespace RiftRail
{
    public sealed class RailBossEncounter : MonoBehaviour
    {
        public enum EncounterState { Waiting, Boss, Flight, Resumed }

        private const float ApproachDistance = 14f;
        private const float IntroDuration = 1.4f;
        private const float FirstWarningDuration = 1.8f;
        private const float WarningDuration = 1.2f;
        private const float SweepDuration = 0.3f;
        private const float FollowUpDelay = 1.14f;
        private const int CounterBonusBars = 2;
        private const float BossDuration = 60f;
        private const float SweepApproachTime = 0.22f;
        private const float FollowUpRecoveryTime = 0.25f;
        private static readonly float[] RoundStarts = { 0f, 6.1f, 12.1f, 18f, 24f, 30f, 36.1f, 42.1f, 48f, 54f };
        private const float FlightDuration = 6f;
        private const float WarningLead = 2f;
        public const int FlightPickupCount = 6;

        [SerializeField] private RunnerController runner;
        [SerializeField] private GameObject guardian;
        [SerializeField] private Collider weakPoint;
        [SerializeField] private GameObject warningLine;
        [SerializeField] private GameObject sweepLine;
        [SerializeField] private GameObject shuttle;
        private Vector3 shuttleRestPosition;
        [SerializeField] private GameObject pickupTemplate;
        [SerializeField] private Transform flightObjects;

        [Header("Scoring")]
        [SerializeField] private ScoreRules scoreRules;
        [SerializeField, Min(1)] private int bossMaxHealth = 1200;

        [Header("Boss sequence")]
        [SerializeField, Min(1f)] private float bossInterval = 600f;
        [SerializeField, Min(1)] private int bossCount = 9;
        [Tooltip("每场 Boss 的血格数；不足时用最后一档。")]
        [SerializeField] private int[] bossBars = { 3, 4, 5, 5, 6, 6, 7, 7, 8 };
        [Tooltip("L 低扫，H 高扫，R 低接高，D 高接低，B 双低。")]
        [SerializeField] private string[] bossPatterns = { "LHLHL", "LLHLH", "HLRDL", "LDHLR", "HBRLD", "LRDHB", "HDHRD", "LBDRB", "HDBRD" };

        private readonly List<GameObject> pickups = new();
        private int damageDealt;
        private int bossIndex;
        private float nextBossX;
        private float lastBossX;
        private float lastBossClearEnd;
        private float flightClearEnd;
        private float elapsed;
        private float introElapsed;
        private int announcedStrike = -1;
        private bool sweepAnnounced;
        private int observedStrikes;
        private bool missedDodge;
        private bool counterSpent;
        private BossVisual bossVisual;
        private Renderer warningRenderer;
        private Renderer sweepRenderer;
        private MaterialPropertyBlock sweepColor;
        private Vector3 warningScale;

        public EncounterState State { get; private set; }
        public int BossHealth { get; private set; }
        public int Round { get; private set; }
        public bool WeakPointOpen => State == EncounterState.Boss && weakPoint.enabled;
        public bool CounterAvailable => bossIndex >= 2 && WeakPointOpen && !missedDodge && !counterSpent
            && observedStrikes == (HasFollowUp ? 3 : 1);
        public string FailureContext { get; private set; }
        public int PassedBosses { get; private set; }
        internal float PostBossClearEnd => State == EncounterState.Flight ? flightClearEnd : lastBossClearEnd;
        internal (int Bonus, int HealthAfter, int MaxBars, float At) LastCounterHit { get; private set; }
        private char Attack => string.IsNullOrEmpty(Pattern) ? 'L' : Pattern[Round % Pattern.Length];
        public bool HasFollowUp => Attack is 'R' or 'D' or 'B';
        public int AttackBeat => HasFollowUp && TimeInRound >= WarningForRound(Round) + SweepDuration ? 1 : 0;
        public bool AttacksLow => AttackBeat == 0 ? Attack is not ('H' or 'D') : Attack is not 'R';
        public string BossName => BossVisual.NameFor(bossIndex);
        public string AttackName => Attack switch
        {
            'R' => "挑空连扫",
            'D' => "坠刃连扫",
            'B' => "双重震轨",
            _ => AttacksLow ? "低扫" : "高扫"
        };

        private float TimeInRound => IntroActive ? 0f : elapsed - RoundStart(Round);
        private float StrikeAt => WarningForRound(Round) + AttackBeat * FollowUpDelay;
        public int BossIndex => bossIndex;
        public float NextBossX => nextBossX;
        public int BossCount => bossCount;
        public bool HasNextBoss => bossIndex + 1 < bossCount;
        private string Pattern => bossPatterns != null && bossPatterns.Length > 0
            ? bossPatterns[Mathf.Clamp(bossIndex, 0, bossPatterns.Length - 1)]
            : "LHL";

        public int BossMaxBars => Mathf.Max(1,
            bossBars != null && bossBars.Length > 0
                ? bossBars[Mathf.Clamp(bossIndex, 0, bossBars.Length - 1)]
                : 3);
        public bool Incoming => State == EncounterState.Waiting
            && runner.Phase == RunnerController.RunPhase.Running
            && runner.TrackX >= nextBossX - ApproachDistance;
        public bool AttackClear => runner != null && (AttacksLow ? runner.TrackY > 1.25f : runner.IsSliding);
        public bool PlayerOnDangerSide => runner != null && !AttackClear;
        public bool IntroActive => State == EncounterState.Boss && introElapsed < IntroDuration;
        public float WarningRemaining
        {
            get
            {
                if (State != EncounterState.Boss)
                    return 0f;
                if (IntroActive)
                    return (IntroDuration - introElapsed) + FirstWarningDuration;
                return Mathf.Max(0f, StrikeAt - TimeInRound);
            }
        }
        public float Remaining => Mathf.Max(0f, BossDuration - elapsed);
        public int DamageScore { get; private set; }
        public int KillScore { get; private set; }
        public int TimeScore { get; private set; }
        public int FlightScore { get; private set; }
        public int FlightPickupsCollected { get; private set; }
        public int PickupScore { get; private set; }
        public int HealthScore { get; private set; }
        public int MobScore { get; private set; }

        public int BossMaxHealth => bossMaxHealth;

        /// <summary>计分配置；场景里没挂就用默认 100% 加成。</summary>
        public ScoreRules Rules => scoreRules ??= new ScoreRules();

        /// <summary>竞技场距离分，走原作公式（距离 × 加成 × 100）。</summary>
        public long DistanceScore => Rules.DistanceScore(runner != null ? runner.Distance : 0f);

        /// <summary>课程自创段：守卫三段与飞行奖励，不计入竞技场分。</summary>
        public long CourseScore => DamageScore + HealthScore + KillScore + TimeScore + FlightScore;

        /// <summary>竞技场分 = 距离 + 忍币。Boss 段和杀怪段在 P1 / P2 接进来。</summary>
        public long ArenaScore => DistanceScore + PickupScore + MobScore;

        public long Score => ArenaScore + CourseScore;

        /// <summary>打死一只小妖，按原作杀怪公式记分。</summary>
        public void AddMobKill(MobKind kind)
        {
            long gained = Rules.MobScore(kind);
            if (gained > 0)
                MobScore += (int)gained;
        }

        /// <summary>吃到忍币，按原作忍币公式记分。</summary>
        public void AddCoin(CoinKind kind, int count = 1)
        {
            long gained = Rules.CoinScore(kind, count);
            if (gained > 0)
                PickupScore += (int)gained;
        }

        private void Awake()
        {
            shuttleRestPosition = shuttle.transform.localPosition;
            ResetSequence();
            bossVisual = BossVisual.Attach(guardian != null ? guardian.transform : null);
            warningRenderer = warningLine.GetComponentInChildren<Renderer>(true);
            sweepRenderer = sweepLine.GetComponentInChildren<Renderer>(true);
            sweepColor = new MaterialPropertyBlock();
            warningScale = warningLine.transform.localScale;
        }

        private void LateUpdate()
        {
            if (State == EncounterState.Flight)
                shuttle.transform.localPosition = shuttleRestPosition - Vector3.right * runner.FlightWalkOffset;
        }

        private void ResetSequence()
        {
            bossCount = Mathf.Max(1, bossCount);
            bossIndex = 0;
            nextBossX = BossTrackX(bossIndex);
            lastBossX = float.NegativeInfinity;
            lastBossClearEnd = float.NegativeInfinity;
        }

        private float BossTrackX(int index) => runner.DistanceTrackOrigin + (index + 1) * bossInterval;

        internal bool RequiresClearTrack(float start, float end)
        {
            if (end > lastBossX - 26f && start < lastBossClearEnd)
                return true;

            float clearEnd = State == EncounterState.Flight ? flightClearEnd : BossClearEnd();
            return State != EncounterState.Resumed && end > nextBossX - 26f && start < clearEnd;
        }

        // 用世界坐标预留战斗与落地空间；暂停距离计数不会改变角色在轨道上的位置。
        private float BossClearEnd() => nextBossX + runner.SlideSpeedAtTier(bossIndex) * (IntroDuration + BossDuration)
            + runner.SpeedAtTier(bossIndex) * FlightDuration + 8f;

        private void OnEnable() => runner.PhaseChanged += OnRunnerPhase;
        private void OnDisable() => runner.PhaseChanged -= OnRunnerPhase;

        private void OnRunnerPhase(RunnerController.RunPhase phase)
        {
            if (phase == RunnerController.RunPhase.Running)
                return;

            if (phase == RunnerController.RunPhase.Failed && State == EncounterState.Boss)
            {
                string beat = HasFollowUp ? $" · 第 {AttackBeat + 1} 击" : string.Empty;
                FailureContext = $"第 {bossIndex + 1} 位守卫 {BossName} · {AttackName}{beat}";
            }

            HideBoss();
            HideFlight();
            if (phase == RunnerController.RunPhase.Ready)
            {
                State = EncounterState.Waiting;
                ResetSequence();
                elapsed = 0f;
                introElapsed = IntroDuration;
                Round = 0;
                BossHealth = 0;
                FailureContext = string.Empty;
                PassedBosses = 0;
                LastCounterHit = default;
                DamageScore = KillScore = TimeScore = FlightScore = PickupScore = HealthScore = MobScore = 0;
                FlightPickupsCollected = 0;
                damageDealt = 0;
                announcedStrike = -1;
                sweepAnnounced = false;
            }
            else
            {
                State = EncounterState.Resumed;
            }
        }

        private void FixedUpdate()
        {
            if (runner.Phase != RunnerController.RunPhase.Running)
                return;

            switch (State)
            {
                case EncounterState.Waiting when runner.TrackX >= nextBossX:
                    runner.PauseDistance((bossIndex + 1) * bossInterval);
                    State = EncounterState.Boss;
                    BossHealth = BossMaxBars;
                    elapsed = 0f;
                    introElapsed = 0f;
                    Round = 0;
                    ResetCounter();
                    announcedStrike = -1;
                    sweepAnnounced = false;
                    bossVisual?.ShowGuardian(bossIndex);
                    ShowBossPhase();
                    break;
                case EncounterState.Boss:
                    if (introElapsed < IntroDuration)
                    {
                        introElapsed = Mathf.Min(IntroDuration, introElapsed + Time.fixedDeltaTime);
                        ShowBossPhase();
                        break;
                    }

                    elapsed += Time.fixedDeltaTime;
                    if (elapsed >= BossDuration - 0.0001f)
                    {
                        elapsed = BossDuration;
                        BeginBonusFlight(false);
                    }
                    else
                    {
                        ShowBossPhase();
                    }
                    break;
                case EncounterState.Flight:
                    if (runner.IsFlying)
                        CollectNearbyPickups();
                    else
                    {
                        HideFlight();
                        lastBossX = nextBossX;
                        lastBossClearEnd = flightClearEnd;
                        runner.AdvanceSpeedTier();
                        if (HasNextBoss)
                        {
                            bossIndex++;
                            nextBossX = BossTrackX(bossIndex);
                            State = EncounterState.Waiting;
                        }
                        else
                        {
                            State = EncounterState.Resumed;
                        }
                    }
                    break;
            }
        }

        private void ShowBossPhase()
        {
            bool intro = introElapsed < IntroDuration;
            int round = intro ? 0 : RoundForElapsed(elapsed);
            if (round != Round)
            {
                Round = round;
                ResetCounter();
            }
            float strikeAt = StrikeAt;
            float timeInRound = TimeInRound;
            bool warning = !intro && timeInRound < strikeAt;
            bool sweeping = !intro && !warning && timeInRound < strikeAt + SweepDuration;
            bool telegraph = intro || warning;
            bool low = AttacksLow;
            float dangerY = low ? 0.5f : 1.72f;
            Vector3 linePosition = new Vector3(runner.TrackX + WarningLead, dangerY, 0f);

            guardian.transform.position = new Vector3(runner.TrackX + 5.5f, 1.15f, 0f);
            guardian.SetActive(true);
            weakPoint.transform.localPosition = new Vector3(-0.68f, -0.12f, 0f);
            weakPoint.gameObject.SetActive(!telegraph && !sweeping);
            weakPoint.enabled = !telegraph && !sweeping;
            warningLine.transform.position = linePosition;
            sweepLine.transform.position = linePosition;
            warningLine.SetActive(telegraph);
            sweepLine.SetActive(sweeping && bossVisual == null);
            float charge = intro ? introElapsed / IntroDuration * 0.25f :
                Mathf.Clamp01(1f - (strikeAt - timeInRound) / (AttackBeat == 0 ? WarningForRound(Round) : FollowUpDelay - SweepDuration));
            Color tellColor = low ? new Color(1f, 0.51f, 0.19f) : new Color(0.79f, 0.48f, 1f);
            TintSweep(warningRenderer, Color.Lerp(tellColor * 0.58f, tellColor, charge));
            TintSweep(sweepRenderer, tellColor);
            warningLine.transform.localScale = new Vector3(warningScale.x, warningScale.y * Mathf.Lerp(0.8f, 1.25f, charge), warningScale.z);
            bool gathering = warning && AttackBeat == 1 &&
                timeInRound < WarningForRound(Round) + SweepDuration + FollowUpRecoveryTime;
            float untilStrike = strikeAt - timeInRound;
            float approach = warning && untilStrike <= SweepApproachTime
                ? 1f - untilStrike / SweepApproachTime : -1f;
            float impact = sweeping ? Mathf.Clamp01((timeInRound - strikeAt) / SweepDuration) : -1f;
            bossVisual?.SetPose(low, charge, sweeping, !telegraph && !sweeping, gathering);
            bossVisual?.SetSweep(new Vector3(runner.TrackX, dangerY, -1.05f), tellColor, approach, impact);
            AnnounceStrike(warning, sweeping);

            if (sweeping)
            {
                observedStrikes |= 1 << AttackBeat;
                if (!AttackClear)
                {
                    missedDodge = true;
                    runner.FailBossAttack();
                }
            }
        }

        private void ResetCounter()
        {
            observedStrikes = 0;
            missedDodge = false;
            counterSpent = false;
        }

        private static float WarningForRound(int round) =>
            round == 0 ? FirstWarningDuration : WarningDuration;

        private static int RoundForElapsed(float time)
        {
            int round = RoundStarts.Length - 1;
            while (round > 0 && time < RoundStarts[round])
                round--;
            return round;
        }

        private static float RoundStart(int round) => RoundStarts[round];

        public bool TryHit(Collider target, int damage)
        {
            if (target != weakPoint || !WeakPointOpen || Remaining <= 0f)
                return false;

            int bonus = 0;
            if (CounterAvailable)
            {
                counterSpent = true;
                bonus = Mathf.Clamp(BossHealth - damage, 0, CounterBonusBars);
            }

            int applied = Mathf.Min(damage + bonus, BossHealth);
            BossHealth -= applied;
            if (bonus > 0)
            {
                LastCounterHit = (bonus, BossHealth, BossMaxBars, Time.unscaledTime);
                RunnerFeedback.Hit(weakPoint.transform.position, true);
            }
            bossVisual?.FlashCore(bonus > 0);
            int perBar = Mathf.Max(1, bossMaxHealth / 3);
            damageDealt += applied * perBar;
            DamageScore = (int)Rules.BossDamageScore(damageDealt);
            HealthScore += applied * (int)Rules.BossHealthBreakScore(bossMaxHealth);
            if (BossHealth == 0)
            {
                KillScore += (int)Rules.BossFullBreakScore(bossMaxHealth);
                TimeScore += (int)Rules.BossTimeScore(Remaining);
                BeginBonusFlight(true);
            }
            return true;
        }

        private void BeginBonusFlight(bool defeated)
        {
            if (defeated)
                RunnerFeedback.BossDefeated(weakPoint.transform.position);
            else
                RunnerFeedback.Flight();

            PassedBosses = bossIndex + 1;
            // 已生成的前方路段仍是安全走廊，提前击破后只预留飞行和落地需要的空间。
            flightClearEnd = runner.TrackX + Mathf.Max(EndlessTrack.SpawnAhead, runner.RunSpeed * FlightDuration + 8f);
            HideBoss();
            State = EncounterState.Flight;
            runner.ResumeDistance();
            float startX = runner.TrackX;
            runner.BeginFlight(FlightDuration);
            shuttle.transform.localPosition = shuttleRestPosition;
            shuttle.SetActive(true);
            FlightPickupsCollected = 0;

            for (int i = 0; i < FlightPickupCount; i++)
            {
                var pickup = Instantiate(pickupTemplate, flightObjects);
                pickup.name = "Flight Pickup";
                float x = startX + runner.RunSpeed * (1f + i * (5f / 6f));
                pickup.transform.position = new Vector3(x, i % 2 == 0 ? 2f : 3.7f, 0f);
                pickup.SetActive(true);
                pickups.Add(pickup);
            }
        }

        private void CollectNearbyPickups()
        {
            foreach (var pickup in pickups)
            {
                if (!pickup.activeSelf)
                    continue;
                Vector3 target = pickup.transform.position;
                if (Mathf.Abs(target.x - runner.TrackX) <= runner.RunSpeed * (0.55f / 6f) && Mathf.Abs(target.y - runner.TrackY) <= 0.50f)
                {
                    FlightScore += 30;
                    FlightPickupsCollected++;
                    pickup.SetActive(false);
                    RunnerFeedback.Pickup(target);
                }
            }
        }

        private void TintSweep(Renderer target, Color color)
        {
            if (target == null)
                return;
            color.a = 1f;
            sweepColor.SetColor("_BaseColor", color);
            sweepColor.SetColor("_Color", color);
            target.SetPropertyBlock(sweepColor);
        }

        private void AnnounceStrike(bool warning, bool sweeping)
        {
            int strike = Round * 2 + AttackBeat;
            if (warning && announcedStrike != strike)
            {
                announcedStrike = strike;
                sweepAnnounced = false;
                RunnerFeedback.Warning();
            }

            if (sweeping && !sweepAnnounced)
            {
                sweepAnnounced = true;
                RunnerFeedback.Sweep();
            }
        }

        private void HideBoss()
        {
            guardian.SetActive(false);
            weakPoint.enabled = false;
            warningLine.SetActive(false);
            sweepLine.SetActive(false);
        }

        private void HideFlight()
        {
            shuttle.SetActive(false);
            foreach (var pickup in pickups)
            {
                pickup.SetActive(false);
                Destroy(pickup);
            }
            pickups.Clear();
        }
    }
}
