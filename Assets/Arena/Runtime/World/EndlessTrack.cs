using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace RiftRail
{
    /// <summary>
    /// One continuous ground route. Segments are 24 m long; the opening copies
    /// the Raven's Nest section, and the same section repeats after the boss.
    /// </summary>
    public sealed class EndlessTrack : MonoBehaviour
    {
        private const float SegmentLength = 24f;
        private const float Ahead = 48f;
        private const float Behind = 32f;
        private const string BestDistanceKey = "RiftRail.Endless.BestDistance";

        private const int Straight = 0;
        private const int Gap = 1;
        private const int Spikes = 2;
        private const int LowBlade = 3;
        private const int Rope = 4;
        private const int CoinLine = 5;

        private static readonly string[] BasePrefabNames = { "Straight", "Gap", "Straight", "Straight", "Straight", "Straight" };
        private static readonly string[] KindNames = { "Straight", "Gap", "Spikes", "HangingSpikes", "Rope", "CoinLine" };

        // A copy of the Raven's Nest opening: gap, spikes, rope over the spike
        // pit, overhead spikes, then a coin line. No invented saws or drones.
        private static readonly int[] Opening = { Straight, Gap, Spikes, Rope, LowBlade, CoinLine, Straight };

        // The same section repeats after the boss instead of shuffling new ideas in.
        private static readonly int[] Loop = { Gap, Spikes, Rope, LowBlade, CoinLine, Straight };

        [SerializeField] private RunnerController runner;
        [SerializeField] private Transform segments;
        [SerializeField, Min(0), Tooltip("Reserved for deterministic test setup; the NMD3 section is fixed.")] private int seed;

        private readonly Queue<(int Kind, float EndX, GameObject Instance)> active = new();
        private ObjectPool<GameObject>[] pools;
        private int nextIndex;
        private int resumeIndex = int.MaxValue;

        public int BestDistance { get; private set; }

        private void Awake()
        {
            BestDistance = PlayerPrefs.GetInt(BestDistanceKey);
        }

        private void OnEnable() => runner.PhaseChanged += OnRunnerPhaseChanged;

        private void OnDisable() => runner.PhaseChanged -= OnRunnerPhaseChanged;

        private void Start()
        {
            var prefabs = new GameObject[BasePrefabNames.Length];
            for (int kind = 0; kind < BasePrefabNames.Length; kind++)
            {
                prefabs[kind] = Resources.Load<GameObject>($"Routes/{BasePrefabNames[kind]}");
                if (prefabs[kind] == null)
                {
                    Debug.LogError($"Missing endless track prefab: {BasePrefabNames[kind]}.", this);
                    enabled = false;
                    return;
                }
            }

            pools = new ObjectPool<GameObject>[prefabs.Length];
            for (int kind = 0; kind < prefabs.Length; kind++)
            {
                GameObject prefab = prefabs[kind];
                int capturedKind = kind;
                pools[kind] = new ObjectPool<GameObject>(
                    () => CreateSegment(prefab, capturedKind),
                    actionOnRelease: instance => instance.SetActive(false),
                    actionOnDestroy: instance => Destroy(instance),
                    defaultCapacity: 2,
                    maxSize: 2);
            }

            ResetTrack();
            CreateRopes();
        }

        private void CreateRopes()
        {
            // The Raven's Nest rope: jump, press down to fast-fall, then press
            // up near the cable to land on it. The spike pit stays underneath.
            RopeSpan.Create(transform, 74f, 94f, 1.55f);
        }

        private GameObject CreateSegment(GameObject prefab, int kind)
        {
            var instance = Instantiate(prefab, segments);
            instance.name = KindNames[kind];
            GroundTrapBuilder.AddGroundDeck(instance);

            switch (kind)
            {
                case Spikes:
                    GroundTrapBuilder.AddSpikes(instance);
                    break;
                case LowBlade:
                    GroundTrapBuilder.AddHangingSpikes(instance);
                    break;
                case Rope:
                    GroundTrapBuilder.AddSpikes(instance);
                    break;
                case CoinLine:
                    GroundTrapBuilder.AddEnergyCells(instance);
                    GroundTrapBuilder.AddCoinArc(instance);
                    GroundTrapBuilder.AddMobs(instance);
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
            resumeIndex = int.MaxValue;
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
                int kind = PickKind();
                GameObject instance = pools[kind].Get();
                instance.transform.localPosition = Vector3.right * startX;
                instance.SetActive(true);
                active.Enqueue((kind, startX + SegmentLength, instance));
                nextIndex++;
            }
        }

        public void ResumeNormalTrack(float landingX)
        {
            resumeIndex = Mathf.CeilToInt((landingX + 6f) / SegmentLength);
            float boundary = resumeIndex * SegmentLength;
            int count = active.Count;
            for (int i = 0; i < count; i++)
            {
                var placement = active.Dequeue();
                if (placement.EndX <= boundary)
                    active.Enqueue(placement);
                else
                    pools[placement.Kind].Release(placement.Instance);
            }

            nextIndex = Mathf.Min(nextIndex, resumeIndex);
            UpdateWindow();
        }

        private int PickKind()
        {
            if (nextIndex < Opening.Length)
                return Opening[nextIndex];

            // Keep the approach and landing safe; hand-authored traps resume afterwards.
            if (nextIndex >= Opening.Length && nextIndex < resumeIndex)
                return Straight;

            return Loop[(nextIndex - Opening.Length) % Loop.Length];
        }

        private void RecycleFirst()
        {
            var placement = active.Dequeue();
            pools[placement.Kind].Release(placement.Instance);
        }
    }
}