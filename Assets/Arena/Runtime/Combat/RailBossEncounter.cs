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
        private const float FirstRoundEnd = 4.8f;
        private const float SecondRoundEnd = 9.0f;
        private const float BossDuration = 12.6f;
        private const float FlightDuration = 6f;
        private const float WarningLead = 2f;
        private static readonly float[] PickupOffsets = { 6f, 11f, 16f, 21f, 26f, 31f };

        [SerializeField] private RunnerController runner;
        [SerializeField] private EndlessTrack track;
        [SerializeField] private GameObject guardian;
        [SerializeField] private Collider weakPoint;
        [SerializeField] private GameObject warningLine;
        [SerializeField] private GameObject sweepLine;
        [SerializeField] private GameObject shuttle;
        [SerializeField] private GameObject pickupTemplate;
        [SerializeField] private Transform flightObjects;

        [Header("Scoring")]
        [SerializeField] private ScoreRules scoreRules;
        [SerializeField, Min(1)] private int bossMaxHealth = 1200;

        [Header("Boss sequence")]
        [SerializeField, Min(0f)] private float firstBossX = 170f;
        [SerializeField, Min(1)] private int bossCount = 9;
        [SerializeField, Min(0f)] private float bossGap = 90f;
        [Tooltip("每场 Boss 的血格数；不足时用最后一档。")]
        [SerializeField] private int[] bossBars = { 3, 4, 5, 5, 6, 6, 7, 7, 8 };
        [Tooltip("每场 Boss 的招式序列：L = 低扫（跳），H = 高扫（滑）。不足时用最后一档。")]
        [SerializeField] private string[] bossPatterns = { "LHL", "LLH", "HLH", "LHH", "HLH", "LLH", "HLH", "LHL", "HHH" };

        private readonly List<GameObject> pickups = new();
        private int damageDealt;
        private int bossIndex;
        private float nextBossX;
        private float elapsed;
        private float introElapsed;
        private int announcedRound = -1;
        private bool sweepAnnounced;

        public EncounterState State { get; private set; }
        public int BossHealth { get; private set; }
        public int Round { get; private set; }
        public bool WeakPointOpen => State == EncounterState.Boss && weakPoint.enabled;
        public bool AttacksLow => Pattern[Mathf.Clamp(Round, 0, Pattern.Length - 1)] != 'H';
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
                float timeInRound = elapsed - RoundStart(Round);
                return Mathf.Max(0f, WarningForRound(Round) - timeInRound);
            }
        }
        public float Remaining => Mathf.Max(0f, BossDuration - elapsed);
        public int DamageScore { get; private set; }
        public int KillScore { get; private set; }
        public int TimeScore { get; private set; }
        public int FlightScore { get; private set; }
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
            ResetSequence();
            BossVisual.Attach(guardian != null ? guardian.transform : null);
        }

        private void ResetSequence()
        {
            bossCount = Mathf.Max(1, bossCount);
            bossIndex = 0;
            nextBossX = firstBossX;
        }

        private void OnEnable() => runner.PhaseChanged += OnRunnerPhase;
        private void OnDisable() => runner.PhaseChanged -= OnRunnerPhase;

        private void OnRunnerPhase(RunnerController.RunPhase phase)
        {
            if (phase == RunnerController.RunPhase.Running)
                return;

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
                DamageScore = KillScore = TimeScore = FlightScore = PickupScore = HealthScore = MobScore = 0;
                damageDealt = 0;
                announcedRound = -1;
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
                    State = EncounterState.Boss;
                    BossHealth = BossMaxBars;
                    elapsed = 0f;
                    introElapsed = 0f;
                    announcedRound = -1;
                    sweepAnnounced = false;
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
                        if (HasNextBoss)
                        {
                            bossIndex++;
                            nextBossX = runner.TrackX + bossGap;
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
            Round = intro ? 0 : RoundForElapsed(elapsed);
            float timeInRound = intro ? 0f : elapsed - RoundStart(Round);
            float warningDuration = WarningForRound(Round);
            bool warning = !intro && timeInRound < warningDuration;
            bool sweeping = !intro && !warning && timeInRound < warningDuration + SweepDuration;
            bool telegraph = intro || warning;
            float dangerY = AttacksLow ? 0.5f : 1.72f;
            Vector3 linePosition = new Vector3(runner.TrackX + WarningLead, dangerY, 0f);

            guardian.transform.position = new Vector3(runner.TrackX + 5.5f, 1.15f, 0f);
            guardian.SetActive(true);
            weakPoint.transform.localPosition = new Vector3(-0.68f, -0.12f, 0f);
            weakPoint.gameObject.SetActive(!telegraph && !sweeping);
            weakPoint.enabled = !telegraph && !sweeping;
            warningLine.transform.position = linePosition;
            sweepLine.transform.position = linePosition;
            warningLine.SetActive(telegraph);
            sweepLine.SetActive(sweeping);
            AnnounceRound(warning, sweeping);

            if (sweeping && !AttackClear)
                runner.FailBossAttack();
        }

        private static float WarningForRound(int round) =>
            round == 0 ? FirstWarningDuration : WarningDuration;

        private static int RoundForElapsed(float time) =>
            time < FirstRoundEnd ? 0 : time < SecondRoundEnd ? 1 : 2;

        private static float RoundStart(int round) =>
            round <= 0 ? 0f : round == 1 ? FirstRoundEnd : SecondRoundEnd;

        public bool TryHit(Collider target, int damage)
        {
            if (target != weakPoint || !WeakPointOpen || Remaining <= 0f)
                return false;

            int applied = Mathf.Min(damage, BossHealth);
            BossHealth -= applied;
            int perBar = Mathf.Max(1, bossMaxHealth / 3);
            damageDealt += applied * perBar;
            DamageScore = (int)Rules.BossDamageScore(damageDealt);
            HealthScore += applied * (int)Rules.BossHealthBreakScore(bossMaxHealth);
            if (BossHealth == 0)
            {
                KillScore = (int)Rules.BossFullBreakScore(bossMaxHealth);
                TimeScore = (int)Rules.BossTimeScore(Remaining);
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

            HideBoss();
            State = EncounterState.Flight;
            float startX = runner.TrackX;
            track.ResumeNormalTrack(startX + runner.RunSpeed * FlightDuration);
            runner.BeginFlight(FlightDuration);
            shuttle.SetActive(true);

            for (int i = 0; i < PickupOffsets.Length; i++)
            {
                var pickup = Instantiate(pickupTemplate, flightObjects);
                pickup.name = "Flight Pickup";
                pickup.transform.position = new Vector3(startX + PickupOffsets[i], i % 2 == 0 ? 2f : 3.7f, 0f);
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
                if (Mathf.Abs(target.x - runner.TrackX) <= 0.55f && Mathf.Abs(target.y - runner.TrackY) <= 0.50f)
                {
                    FlightScore += 30;
                    pickup.SetActive(false);
                    RunnerFeedback.Pickup(target);
                }
            }
        }

        private void AnnounceRound(bool warning, bool sweeping)
        {
            if (warning && announcedRound != Round)
            {
                announcedRound = Round;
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