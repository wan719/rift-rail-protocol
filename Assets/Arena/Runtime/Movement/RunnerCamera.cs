using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// Side-view follow camera with a readable amount of speed feedback:
    /// a slight look-ahead, a wider frame during the boss and flight, and short shakes on impacts.
    /// </summary>
    public sealed class RunnerCamera : MonoBehaviour
    {
        [SerializeField] private Transform runner;
        [SerializeField, Min(0f)] private float lookAhead = 3.5f;
        [SerializeField] private RailBossEncounter encounter;
        [SerializeField, Min(0f)] private float followSharpness = 8f;
        [SerializeField, Min(0f)] private float zoomSharpness = 4f;
        [SerializeField, Min(0f)] private float bossOrthoSize = 5.75f;
        [SerializeField, Min(0f)] private float flightOrthoSize = 6.15f;

        [Header("Depth")]
        [Tooltip("俯角：相机稍微低头，露出路面顶面和物体侧面。角度一大，横梁在画面上就会斜。")]
        [SerializeField, Range(0f, 20f)] private float pitchDegrees = 2f;
        [Tooltip("偏航：俯角和偏航同时不为 0 时，横向梁体会在画面上倾斜，所以这里保持正侧位。")]
        [SerializeField, Range(0f, 20f)] private float yawDegrees = 0f;
        [Tooltip("开始界面：相机后退一点，把跑者放在画面右侧，给左侧标题块留位置。")]
        [SerializeField, Range(0f, 12f)] private float titleOffset = 6.5f;

        private Camera view;
        private RunnerController runnerController;
        private float baseY;
        private float baseZ;
        private float baseOrthoSize;
        private float viewDistance;
        private float focusX;
        private float shakeStrength;
        private float shakeRemaining;
        private float shakeDuration;
        private float punch;

        public static RunnerCamera Instance { get; private set; }

        private void Awake()
        {
            view = GetComponent<Camera>();
            if (view != null)
                baseOrthoSize = view.orthographicSize;
            baseY = transform.position.y;
            baseZ = transform.position.z;
            viewDistance = Mathf.Max(0.01f, Mathf.Abs(baseZ));
            transform.rotation = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
            if (encounter == null)
                encounter = FindFirstObjectByType<RailBossEncounter>();
            if (runner != null)
                runnerController = runner.GetComponent<RunnerController>();
            if (runnerController == null)
                runnerController = FindFirstObjectByType<RunnerController>();
            if (runnerController != null)
            {
                runner = runnerController.transform;
                focusX = runner.position.x + lookAhead;
            }

            if (GetComponent<RunnerBackdrop>() == null)
                gameObject.AddComponent<RunnerBackdrop>();
            if (GetComponent<ArenaLighting>() == null)
                gameObject.AddComponent<ArenaLighting>();
            if (GetComponent<DartSpawner>() == null)
                gameObject.AddComponent<DartSpawner>();
        }

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this)
                Instance = null;
        }

        public void Shake(float strength, float duration)
        {
            if (strength <= 0f || duration <= 0f)
                return;

            shakeStrength = Mathf.Max(shakeStrength, strength);
            shakeRemaining = Mathf.Max(shakeRemaining, duration);
            shakeDuration = Mathf.Max(shakeDuration, duration);
        }

        public void Punch(float amount)
        {
            if (amount > 0f)
                punch = Mathf.Max(punch, amount);
        }

        private void LateUpdate()
        {
            if (runnerController == null)
                return;

            float dt = Time.deltaTime;
            float targetX = runner.position.x + lookAhead + (runnerController.IsFlying ? 1.1f : 0f);
            if (runnerController.Phase == RunnerController.RunPhase.Ready)
            {
                // 开始界面把跑者推到画面右侧，左侧留给标题块；开跑后 focusX 会平滑追回正常取景。
                focusX = targetX - titleOffset;
                shakeRemaining = 0f;
                shakeStrength = 0f;
                punch = 0f;
            }
            else
                focusX = Mathf.Lerp(focusX, targetX, 1f - Mathf.Exp(-followSharpness * dt));

            if (view != null)
            {
                float targetSize = baseOrthoSize;
                if (encounter != null)
                {
                    if (encounter.State == RailBossEncounter.EncounterState.Boss)
                        targetSize = bossOrthoSize;
                    else if (encounter.State == RailBossEncounter.EncounterState.Flight)
                        targetSize = flightOrthoSize;
                }
                punch = Mathf.Max(0f, punch - dt * 3.2f);
                float punchedSize = targetSize * (1f - punch);
                view.orthographicSize = Mathf.Lerp(view.orthographicSize, punchedSize,
                    1f - Mathf.Exp(-zoomSharpness * dt));
            }

            Vector2 jolt = Vector2.zero;
            if (shakeRemaining > 0f)
            {
                float decay = Mathf.Clamp01(shakeRemaining / Mathf.Max(0.01f, shakeDuration));
                jolt = Random.insideUnitCircle * (shakeStrength * decay);
                shakeRemaining = Mathf.Max(0f, shakeRemaining - dt);
                if (shakeRemaining <= 0f)
                    shakeStrength = 0f;
            }

            // 相机是斜的：反推位置，让 (focusX, baseY, 0) 仍然落在画面中心。
            Vector3 target = new Vector3(focusX + jolt.x, baseY + jolt.y, 0f);
            transform.position = target - transform.forward * viewDistance;
        }
    }
}
