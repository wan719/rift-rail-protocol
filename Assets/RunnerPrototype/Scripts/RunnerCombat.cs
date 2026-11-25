using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftRail
{
    public sealed class RunnerCombat : MonoBehaviour
    {
        public const int EnergyCapacity = 6;

        private const float CooldownSeconds = 4f;
        private const float HalfFlight = 0.35f;
        private const float BladeRange = 8f;
        private const float PulseRange = 14f;
        private const float PulseSeconds = 0.36f;

        [SerializeField] private RunnerController runner;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private LayerMask droneMask;
        [SerializeField] private Transform bladeVisual;
        [SerializeField] private Transform pulseVisual;

        private readonly Collider[] droneHits = new Collider[16];
        private InputAction weaponAction;
        private InputAction burstAction;
        private float weaponReadyAt;
        private float bladeStartedAt;
        private float bladeOriginX;
        private float bladeHeight;
        private Vector3 bladePosition;
        private float pulseEndsAt;

        public int Energy { get; private set; }
        public float WeaponCooldown => Mathf.Max(0f, weaponReadyAt - Time.time);
        public bool BladeActive { get; private set; }

        private bool IsRunning => runner.Phase == RunnerController.RunPhase.Running;

        private void Awake()
        {
            weaponAction = inputActions.FindAction("Runner/Weapon", throwIfNotFound: true);
            burstAction = inputActions.FindAction("Runner/Burst", throwIfNotFound: true);
            CancelEffects();
        }

        private void OnEnable()
        {
            weaponAction.performed += ThrowBlade;
            burstAction.performed += ReleasePulse;
            runner.PhaseChanged += OnRunnerPhaseChanged;
        }

        private void OnDisable()
        {
            weaponAction.performed -= ThrowBlade;
            burstAction.performed -= ReleasePulse;
            runner.PhaseChanged -= OnRunnerPhaseChanged;
            CancelEffects();
        }

        private void ThrowBlade(InputAction.CallbackContext _)
        {
            if (!IsRunning || WeaponCooldown > 0f)
                return;

            bladeStartedAt = Time.time;
            weaponReadyAt = bladeStartedAt + CooldownSeconds;
            bladeHeight = runner.IsUnderneath ? -1f : 1f;
            bladeOriginX = runner.TrackX + 0.45f;
            bladePosition = new Vector3(bladeOriginX, bladeHeight, 0f);
            bladeVisual.position = bladePosition;
            BladeActive = true;
            bladeVisual.gameObject.SetActive(true);
        }

        private void FixedUpdate()
        {
            if (!BladeActive)
                return;

            // The outbound leg uses the launch position. The return follows the runner without switching sides.
            float leg = Mathf.Clamp((Time.time - bladeStartedAt) / HalfFlight, 0f, 2f);
            float furthestX = bladeOriginX + BladeRange;
            float nextX = leg < 1f
                ? Mathf.Lerp(bladeOriginX, furthestX, leg)
                : Mathf.Lerp(furthestX, runner.TrackX + 0.45f, leg - 1f);
            var next = new Vector3(nextX, bladeHeight, 0f);
            int count = Physics.OverlapCapsuleNonAlloc(bladePosition, next, 0.28f, droneHits, droneMask,
                QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
                if (droneHits[i].TryGetComponent(out DroneTarget target))
                    target.DisableTarget();

            bladePosition = next;
            bladeVisual.position = next;
            if (leg >= 2f)
            {
                BladeActive = false;
                bladeVisual.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (BladeActive)
                bladeVisual.Rotate(0f, 0f, -920f * Time.deltaTime, Space.World);
            if (pulseVisual.gameObject.activeSelf && Time.time >= pulseEndsAt)
                pulseVisual.gameObject.SetActive(false);
        }

        private void ReleasePulse(InputAction.CallbackContext _)
        {
            if (!IsRunning || Energy < EnergyCapacity)
                return;

            Energy = 0;
            float origin = runner.TrackX;
            var center = new Vector3(origin + PulseRange * 0.5f, 0f, 0f);
            int count = Physics.OverlapBoxNonAlloc(center, new Vector3(PulseRange * 0.5f, 2.4f, 0.8f),
                droneHits, Quaternion.identity, droneMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                float x = droneHits[i].transform.position.x;
                if (x >= origin && x <= origin + PulseRange && droneHits[i].TryGetComponent(out DroneTarget target))
                    target.DisableTarget();
            }

            pulseEndsAt = Time.time + PulseSeconds;
            pulseVisual.position = center;
            pulseVisual.gameObject.SetActive(true);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsRunning && other.TryGetComponent(out EnergyCell cell) && cell.TryCollect())
                Energy = Mathf.Min(Energy + 1, EnergyCapacity);
        }

        private void OnRunnerPhaseChanged(RunnerController.RunPhase phase)
        {
            if (phase != RunnerController.RunPhase.Running)
                CancelEffects();

            if (phase == RunnerController.RunPhase.Ready)
            {
                weaponReadyAt = 0f;
                Energy = 0;
            }
        }

        private void CancelEffects()
        {
            BladeActive = false;
            if (bladeVisual != null)
                bladeVisual.gameObject.SetActive(false);
            if (pulseVisual != null)
                pulseVisual.gameObject.SetActive(false);
        }
    }
}
