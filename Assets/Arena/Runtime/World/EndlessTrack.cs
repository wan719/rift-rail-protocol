using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace RiftRail
{
    /// <summary>
    /// 24 米路段拼接。教学段之后安排补给和连续挑战，守卫战与飞行区留直轨。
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
            Supplies,
            DoubleHanging,
            WideGap,
            PulseGates,
            DartBattery,
            RopeSwitchback,
            SpikeSlalom,
            BladeSlalom,
            DartBatteryEarly,
            DartBatteryReward,
        }

        private const float SegmentLength = 24f;
        internal const float SpawnAhead = 48f;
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

        // 一关由五个 24 米小段组成。中段换动作或出招时机，完整一关保留 10–12 道机关。
        private static readonly Segment[][] Courses =
        {
            new[] { Segment.DoubleHanging, Segment.DoubleHanging, Segment.BladeSlalom, Segment.DoubleHanging, Segment.DoubleHanging },
            new[] { Segment.Rope, Segment.Rope, Segment.Combo, Segment.Rope, Segment.Rope },
            new[] { Segment.PulseGates, Segment.PulseGates, Segment.DoubleHanging, Segment.PulseGates, Segment.PulseGates },
            new[] { Segment.SpikeSlalom, Segment.Combo, Segment.DoubleHanging, Segment.Combo, Segment.BladeSlalom },
            new[] { Segment.GapPickup, Segment.WideGap, Segment.GapPickup, Segment.WideGap, Segment.GapPickup },
            new[] { Segment.DartBattery, Segment.DartBattery, Segment.DartBatteryEarly, Segment.DartBattery, Segment.DartBatteryReward },
            new[] { Segment.RopeSwitchback, Segment.Rope, Segment.Combo, Segment.RopeSwitchback, Segment.Rope },
        };
        private const int CourseLength = 6;
        private const int FirstAuthoredTier = 3;

        private static readonly Segment[][] AuthoredCourses =
        {
            new[] { Segment.Rope, Segment.DoubleHanging, Segment.Rope, Segment.PulseGates, Segment.Rope }, // 索道接轨
            new[] { Segment.WideGap, Segment.DartBattery, Segment.DoubleHanging, Segment.GapPickup, Segment.DartBatteryReward }, // 断轨追镖
            new[] { Segment.BladeSlalom, Segment.PulseGates, Segment.DoubleHanging, Segment.SpikeSlalom, Segment.Combo }, // 刃闸交替
            new[] { Segment.DartBatteryEarly, Segment.RopeSwitchback, Segment.DartBattery, Segment.WideGap, Segment.Rope }, // 飞镖索道
            new[] { Segment.PulseGates, Segment.GapPickup, Segment.SpikeSlalom, Segment.RopeSwitchback, Segment.DoubleHanging }, // 脉冲断桥
            new[] { Segment.RopeSwitchback, Segment.WideGap, Segment.DartBatteryReward, Segment.BladeSlalom, Segment.PulseGates }, // 终段连环
        };

        [SerializeField] private RunnerController runner;
        [SerializeField] private Transform segments;
        [SerializeField] private RailBossEncounter encounter;
        [SerializeField, Min(0), Tooltip("0 每局随机；正数重现相同路线。")]
        private int seed;

        private readonly Queue<(Segment Kind, float EndX, GameObject Instance)> active = new();
        private ObjectPool<GameObject>[] pools;
        private int nextIndex;
        private int runSeed;

        public int BestDistance { get; private set; }

        private void Awake()
        {
            BestDistance = PlayerPrefs.GetInt(BestDistanceKey);
            if (encounter == null)
                encounter = FindFirstObjectByType<RailBossEncounter>();
        }

        private void OnEnable() => runner.PhaseChanged += OnRunnerPhaseChanged;

        private void OnDisable() => runner.PhaseChanged -= OnRunnerPhaseChanged;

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

            int kindCount = Enum.GetValues(typeof(Segment)).Length;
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
            Segment.Gap or Segment.GapPickup or Segment.WideGap => GapPrefab,
            Segment.Rope or Segment.RopeSwitchback => RopePrefab,
            _ => StraightPrefab,
        };

        private GameObject CreateSegment(GameObject prefab, Segment kind)
        {
            var instance = Instantiate(prefab, segments);
            instance.name = kind.ToString();
            if (kind == Segment.WideGap)
                GroundTrapBuilder.WidenGap(instance);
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
                case Segment.WideGap:
                    GroundTrapBuilder.AddGapPickups(instance);
                    GroundTrapBuilder.AddHangingSpikes(instance, GroundTrapBuilder.FollowUpBladeX);
                    break;
                case Segment.DoubleHanging:
                    GroundTrapBuilder.AddDoubleHangingSpikes(instance);
                    break;
                case Segment.PulseGates:
                    GroundTrapBuilder.AddPulseGates(instance, runner);
                    break;
                case Segment.DartBattery:
                case Segment.DartBatteryEarly:
                case Segment.DartBatteryReward:
                    GroundTrapBuilder.AddDartBattery(instance, runner, kind);
                    break;
                case Segment.RopeSwitchback:
                    GroundTrapBuilder.AddRopeCourse(instance, switchback: true);
                    break;
                case Segment.SpikeSlalom:
                case Segment.BladeSlalom:
                    GroundTrapBuilder.AddSlalom(instance, startsWithBlade: kind == Segment.BladeSlalom);
                    break;
                case Segment.Supplies:
                    GroundTrapBuilder.AddSupplies(instance);
                    break;
            }

            if (kind is not (Segment.Straight or Segment.Start or Segment.Pickups or Segment.Supplies))
                GroundTrapBuilder.AddApproachMarker(instance,
                    kind is Segment.HangingSpikes or Segment.DoubleHanging or Segment.BladeSlalom or Segment.Rope or Segment.RopeSwitchback);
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
            runSeed = seed > 0 ? seed : UnityEngine.Random.Range(1, int.MaxValue);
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

            // 跳到远处的验收入口时直接铺当前窗口，跳过玩家已经越过的路段。
            nextIndex = Mathf.Max(nextIndex, Mathf.FloorToInt((runnerX - Behind) / SegmentLength));
            while (nextIndex * SegmentLength < runnerX + SpawnAhead)
            {
                float startX = nextIndex * SegmentLength;
                Segment kind = PickKind(nextIndex);
                GameObject instance = pools[(int)kind].Get();
                instance.transform.localPosition = Vector3.right * startX;
                instance.SetActive(true);
                active.Enqueue((kind, startX + SegmentLength, instance));
                nextIndex++;
            }
        }

        private Segment PickKind(int index)
        {
            if (index < Opening.Length)
                return Opening[index];

            float start = index * SegmentLength;
            if (encounter != null && encounter.RequiresClearTrack(start, start + SegmentLength))
                return Segment.Straight;

            if (TryGetAuthoredCourse(out int courseIndex, out int firstChallenge))
            {
                int relativeIndex = index - firstChallenge;
                if (relativeIndex == -1)
                    return Segment.Supplies;
                if (relativeIndex >= 0 && relativeIndex < AuthoredCourses[courseIndex].Length)
                    return AuthoredCourses[courseIndex][relativeIndex];
            }

            int routeIndex = index - Opening.Length;
            int slot = routeIndex % CourseLength;
            if (slot == 0)
                return Segment.Supplies;

            int available = runner.SpeedTier >= 4 ? Courses.Length : runner.SpeedTier >= 2 ? 6 : 4;
            int course = routeIndex / CourseLength;
            return Courses[PickTheme(course, available)][slot - 1];
        }

        private bool TryGetAuthoredCourse(out int courseIndex, out int firstChallenge)
        {
            courseIndex = encounter != null ? encounter.PassedBosses - FirstAuthoredTier : -1;
            firstChallenge = 0;
            if (courseIndex < 0 || courseIndex >= AuthoredCourses.Length)
                return false;

            // 飞行期间就按落地后的路线铺设，先留一整段补给轨道。
            firstChallenge = Mathf.CeilToInt(encounter.PostBossClearEnd / SegmentLength) + 1;
            float start = (firstChallenge - 1) * SegmentLength;
            float end = (firstChallenge + AuthoredCourses[courseIndex].Length) * SegmentLength;
            return !encounter.RequiresClearTrack(start, end);
        }

        private int PickTheme(int course, int available)
        {
            // 每轮把已解锁的主题随机排一遍，同一轮内不重复。
            Span<int> themes = stackalloc int[available];
            for (int index = 0; index < themes.Length; index++)
                themes[index] = index;

            int round = course / available;
            int position = course % available;
            int theme = 0;
            for (int draw = 0; draw <= position; draw++)
            {
                int picked = (int)(WaveRoll(round * Courses.Length + draw) % (uint)available);
                theme = themes[picked];
                themes[picked] = themes[--available];
            }
            return theme;
        }

        private uint WaveRoll(int wave)
        {
            unchecked
            {
                uint value = (uint)runSeed ^ ((uint)wave * 0x9E3779B9u);
                value = (value ^ (value >> 16)) * 0x7FEB352Du;
                value = (value ^ (value >> 15)) * 0x846CA68Bu;
                return value ^ (value >> 16);
            }
        }

        private void RecycleFirst()
        {
            var placement = active.Dequeue();
            pools[(int)placement.Kind].Release(placement.Instance);
        }
    }
}
