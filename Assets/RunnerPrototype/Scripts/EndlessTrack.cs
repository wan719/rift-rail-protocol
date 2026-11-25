using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace RiftRail
{
    public sealed class EndlessTrack : MonoBehaviour
    {
        private const float SegmentLength = 24f;
        private const float Ahead = 48f;
        private const float Behind = 32f;
        private const string BestDistanceKey = "RiftRail.Endless.BestDistance";

        private static readonly string[] PrefabNames =
        {
            "Straight", "Gap", "UpperBarrier", "LowerBarrier", "GapUpperBarrier", "GapLowerBarrier",
            "DroneSolo", "DronePair", "LowBarrier"
        };

        private static readonly int[] Opening = { 1, 2, 3 };

        [SerializeField] private RunnerController runner;
        [SerializeField] private Transform segments;
        [SerializeField, Min(0), Tooltip("Use 0 for a fresh route each run.")] private int seed;

        private readonly Queue<(int Kind, float EndX, GameObject Instance)> active = new();
        private ObjectPool<GameObject>[] pools;
        private System.Random random;
        private int nextIndex;
        private int previousKind;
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
            var prefabs = new GameObject[PrefabNames.Length];
            for (int kind = 0; kind < PrefabNames.Length; kind++)
            {
                prefabs[kind] = Resources.Load<GameObject>($"EndlessTrack/{PrefabNames[kind]}");
                if (prefabs[kind] == null)
                {
                    Debug.LogError($"Missing endless track prefab: {PrefabNames[kind]}.", this);
                    enabled = false;
                    return;
                }
            }

            pools = new ObjectPool<GameObject>[prefabs.Length];
            for (int kind = 0; kind < prefabs.Length; kind++)
            {
                GameObject prefab = prefabs[kind];
                pools[kind] = new ObjectPool<GameObject>(
                    () => CreateSegment(prefab),
                    actionOnRelease: instance => instance.SetActive(false),
                    actionOnDestroy: instance => Destroy(instance),
                    defaultCapacity: 2,
                    maxSize: 2);
            }

            ResetTrack();
        }

        private GameObject CreateSegment(GameObject prefab)
        {
            var instance = Instantiate(prefab, segments);
            instance.name = prefab.name;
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

            random = seed == 0 ? new System.Random() : new System.Random(seed);
            nextIndex = 0;
            resumeIndex = int.MaxValue;
            previousKind = -1;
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
                previousKind = kind;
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
            previousKind = 0;
            UpdateWindow();
        }

        private int PickKind()
        {
            if (nextIndex < Opening.Length)
                return Opening[nextIndex];

            // An uninterrupted rail begins at 168 m and remains through the predicted landing.
            if (nextIndex >= 7 && nextIndex < resumeIndex)
                return 0;

            const int droneSolo = 6;
            const int lowBarrier = 8;
            if (nextIndex == 3)
                return droneSolo;
            if (nextIndex == 4)
                return lowBarrier;
            if (nextIndex == 5)
                return droneSolo + 1;
            if (nextIndex == 6)
                return 4;
            if (nextIndex >= 9 && (nextIndex - 9) % 4 == 0)
                return droneSolo + ((nextIndex - 9) / 4) % 2;
            if (nextIndex >= 9 && (nextIndex - 9) % 6 == 3)
                return lowBarrier;

            const int ordinaryCount = 4;
            if (nextIndex >= 6 && nextIndex % 2 == 0)
                return ordinaryCount + random.Next(2);

            if (previousKind >= ordinaryCount)
                return random.Next(ordinaryCount);

            int pick = random.Next(ordinaryCount - 1);
            return pick < previousKind ? pick : pick + 1;
        }

        private void RecycleFirst()
        {
            var placement = active.Dequeue();
            pools[placement.Kind].Release(placement.Instance);
        }
    }
}
