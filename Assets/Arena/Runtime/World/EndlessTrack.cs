using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace RiftRail
{
    /// <summary>
    /// One continuous ground route. Segments are 24 m long. The opening is a
    /// hand-authored tutorial (run → slide → jump → two-sided rope → pickups →
    /// combo → breather); after every flight landing the track places one
    /// rotating challenge segment, then keeps everything flat into the next boss.
    /// </summary>
    public sealed class EndlessTrack : MonoBehaviour
    {
        public enum Segment
        {
            Straight,
            Start,
            HangingSpikes,
            Gap,
            Rope,
            Pickups,
            Combo,
            GapPickup,
        }

        private const float SegmentLength = 24f;
        private const float Ahead = 48f;
        private const float Behind = 32f;
        private const string BestDistanceKey = "RiftRail.Endless.BestDistance";

        // 只有三种预制体，按路段类型换内容。
        private static readonly string[] PrefabNames = { "Straight", "Gap", "Rope" };
        private const int StraightPrefab = 0;
        private const int GapPrefab = 1;
        private const int RopePrefab = 2;

        // 0–168 米固定编排：起跑 → 悬刺 → 断轨 → 双面绳索 → 拾取 → 组合 → 平直
        private static readonly Segment[] Opening =
        {
            Segment.Start, Segment.HangingSpikes, Segment.Gap, Segment.Rope,
            Segment.Pickups, Segment.Combo, Segment.Straight,
        };

        // 飞行落地后的挑战段轮换：断轨接拾取 → 地刺接滑铲 → 双面绳索
        private static readonly Segment[] Challenge =
        {
            Segment.GapPickup, Segment.Combo, Segment.Rope,
        };

        [SerializeField] private RunnerController runner;
        [SerializeField] private Transform segments;
        [SerializeField] private RailBossEncounter encounter;
        [SerializeField, Min(0), Tooltip("Reserved for deterministic test setup; the layout is fixed.")] private int seed;

        private readonly Queue<(Segment Kind, float EndX, GameObject Instance)> active = new();
        private ObjectPool<GameObject>[] pools;
        private int nextIndex;
        private int challengeIndex = -1;
        private Segment challengeKind;
        private int challengeCursor;

        public int BestDistance { get; private set; }

        private void Awake()
        {
            BestDistance = PlayerPrefs.GetInt(BestDistanceKey);
            if (encounter == null)
                encounter = FindFirstObjectByType<RailBossEncounter>();
        }

        private void OnEnable() => runner.PhaseChanged += OnRunnerPhaseChanged;

        private void OnDisable() => runner.PhaseChanged -= OnRunnerPhaseChanged;

        /// <summary>当前世界 X 落在哪种路段上，以及段内局部 X（给 HUD 提示用）。</summary>
        public bool TryGetSegmentAt(float worldX, out Segment kind, out float localX)
        {
            foreach (var placement in active)
            {
                float startX = placement.EndX - SegmentLength;
                if (worldX < startX || worldX >= placement.EndX)
                    continue;

                kind = placement.Kind;
                localX = worldX - startX;
                return true;
            }

            kind = Segment.Straight;
            localX = 0f;
            return false;
        }

        private void Start()
        {
            var prefabs = new GameObject[PrefabNames.Length];
            for (int i = 0; i < PrefabNames.Length; i++)
            {
                prefabs[i] = Resources.Load<GameObject>($"Routes/{PrefabNames[i]}");
                if (prefabs[i] == null)
                {
                    Debug.LogError($"Missing endless track prefab: {PrefabNames[i]}.", this);
                    enabled = false;
                    return;
                }
            }

            int kindCount = System.Enum.GetValues(typeof(Segment)).Length;
            pools = new ObjectPool<GameObject>[kindCount];
            for (int kind = 0; kind < kindCount; kind++)
            {
                GameObject prefab = prefabs[PrefabIndex((Segment)kind)];
                var capturedKind = (Segment)kind;
                pools[kind] = new ObjectPool<GameObject>(
                    () => CreateSegment(prefab, capturedKind),
                    actionOnRelease: instance => instance.SetActive(false),
                    actionOnDestroy: instance => Destroy(instance),
                    defaultCapacity: 2,
                    maxSize: 2);
            }

            ResetTrack();
        }

        private static int PrefabIndex(Segment kind) => kind switch
        {
            Segment.Gap or Segment.GapPickup => GapPrefab,
            Segment.Rope => RopePrefab,
            _ => StraightPrefab,
        };

        private GameObject CreateSegment(GameObject prefab, Segment kind)
        {
            var instance = Instantiate(prefab, segments);
            instance.name = kind.ToString();
            GroundTrapBuilder.AddGroundDeck(instance);

            switch (kind)
            {
                case Segment.Start:
                    GroundTrapBuilder.AddStartCoins(instance);
                    break;
                case Segment.HangingSpikes:
                    GroundTrapBuilder.AddHangingSpikes(instance, 12f);
                    break;
                case Segment.Rope:
                    GroundTrapBuilder.AddRopeCourse(instance);
                    break;
                case Segment.Pickups:
                    GroundTrapBuilder.AddEnergyCells(instance);
                    GroundTrapBuilder.AddCoinArc(instance);
                    GroundTrapBuilder.AddMobs(instance);
                    break;
                case Segment.Combo:
                    GroundTrapBuilder.AddCombo(instance);
                    break;
                case Segment.GapPickup:
                    GroundTrapBuilder.AddGapPickups(instance);
                    break;
            }

            instance.SetActive(false);
            return instance;
        }

        private void OnRunnerPhaseChanged(RunnerController.RunPhase phase)
        {
            if (phase == RunnerController.RunPhase.Ready && pools != null)
                ResetTrack();

            if (phase == RunnerController.RunPhase.Failed && runner.Distance > BestDistance)
            {
                BestDistance = runner.Distance;
                PlayerPrefs.SetInt(BestDistanceKey, BestDistance);
                PlayerPrefs.Save();
            }
        }

        private void ResetTrack()
        {
            while (active.Count > 0)
                RecycleFirst();

            nextIndex = 0;
            challengeIndex = -1;
            challengeCursor = 0;
            UpdateWindow();
        }

        private void FixedUpdate()
        {
            if (runner.Phase == RunnerController.RunPhase.Running)
                UpdateWindow();
        }

        private void UpdateWindow()
        {
            float runnerX = runner.TrackX;
            while (active.Count > 0 && active.Peek().EndX < runnerX - Behind)
                RecycleFirst();

            while (nextIndex * SegmentLength < runnerX + Ahead)
            {
                float startX = nextIndex * SegmentLength;
                Segment kind = PickKind();
                GameObject instance = pools[(int)kind].Get();
                instance.transform.localPosition = Vector3.right * startX;
                instance.SetActive(true);
                active.Enqueue((kind, startX + SegmentLength, instance));
                nextIndex++;
            }
        }

        /// <summary>
        /// 飞行落地后：先留 6 米安全地面，再放一个完整挑战段；挑战段之前的落地段、
        /// 之后的接敌段都是直轨，Boss 预警和交战区不会碰到障碍。
        /// </summary>
        public void ResumeNormalTrack(float landingX)
        {
            int plannedIndex = Mathf.CeilToInt((landingX + 6f) / SegmentLength);

            // 已经排好的挑战段不要重复占位：同一段里只放一个挑战段。
            if (challengeIndex < 0 || plannedIndex > challengeIndex)
            {
                challengeIndex = plannedIndex;
                challengeKind = Challenge[challengeCursor % Challenge.Length];
                challengeCursor++;
            }

            float boundary = challengeIndex * SegmentLength;
            int count = active.Count;
            for (int i = 0; i < count; i++)
            {
                var placement = active.Dequeue();
                if (placement.EndX <= boundary)
                    active.Enqueue(placement);
                else
                    pools[(int)placement.Kind].Release(placement.Instance);
            }

            nextIndex = Mathf.Min(nextIndex, challengeIndex);
            UpdateWindow();
        }

        private Segment PickKind()
        {
            if (nextIndex < Opening.Length)
                return Opening[nextIndex];

            if (InBossZone(nextIndex))
                return Segment.Straight;

            if (nextIndex == challengeIndex)
                return challengeKind;

            if (IsTailRotation())
                return nextIndex % 2 == 0
                    ? Challenge[(nextIndex / 2) % Challenge.Length]
                    : Segment.Straight;

            return Segment.Straight;
        }

        /// <summary>Boss 预警前 26 米到开打后 80 米都用平直轨道。</summary>
        private bool InBossZone(int index)
        {
            if (encounter == null)
                return false;
            if (encounter.State != RailBossEncounter.EncounterState.Waiting
                && encounter.State != RailBossEncounter.EncounterState.Boss)
                return false;

            float start = index * SegmentLength;
            float bossX = encounter.NextBossX;
            return start + SegmentLength > bossX - 26f && start < bossX + 80f;
        }

        /// <summary>最后一轮 Boss 之后没有下一场，三类挑战段与直轨交替出现。</summary>
        private bool IsTailRotation()
        {
            return encounter != null
                && encounter.State == RailBossEncounter.EncounterState.Resumed
                && !encounter.HasNextBoss;
        }

        private void RecycleFirst()
        {
            var placement = active.Dequeue();
            pools[(int)placement.Kind].Release(placement.Instance);
        }
    }
}
