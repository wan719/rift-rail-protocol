using RiftRail.Scoring;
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
        [SerializeField] private LayerMask targetMask;
        [SerializeField] private RailBossEncounter encounter;
        [SerializeField] private Transform bladeVisual;
        [SerializeField] private Transform pulseVisual;

        private readonly Collider[] droneHits = new Collider[16];
        private InputAction weaponAction;
        private InputAction burstAction;
        private float weaponReadyAt;
        private float bladeStartedAt;
        private float bladeOriginX;
        private float bladeHeight;
        private bool bladeDamagedBoss;
        private Vector3 bladePosition;
        private float pulseEndsAt;
        private TrailRenderer bladeTrail;

        public int Energy { get; private set; }
        public float WeaponCooldown => Mathf.Max(0f, weaponReadyAt - Time.time);
        public bool BladeActive { get; private set; }

        private bool IsRunning => runner.Phase == RunnerController.RunPhase.Running && !runner.IsFlying;

        private void Awake()
        {
            weaponAction = inputActions.FindAction("Runner/Weapon", throwIfNotFound: true);
            burstAction = inputActions.FindAction("Runner/Burst", throwIfNotFound: true);
            SetupBladeTrail();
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
            bladeHeight = 1f;
            bladeOriginX = runner.TrackX + 0.45f;
            bladePosition = new Vector3(bladeOriginX, bladeHeight, 0f);
            bladeVisual.position = bladePosition;
            bladeDamagedBoss = false;
            BladeActive = true;
            bladeVisual.gameObject.SetActive(true);
            if (bladeTrail != null)
            {
                bladeTrail.Clear();
                bladeTrail.emitting = true;
            }
            RunnerFeedback.Blade();
        }

        private void FixedUpdate()
        {
            if (!IsRunning)
            {
                if (BladeActive || pulseVisual.gameObject.activeSelf)
                    CancelEffects();
                return;
            }
            if (!BladeActive)
                return;

            // The outbound leg uses the launch position. The return follows the runner without switching sides.
            float leg = Mathf.Clamp((Time.time - bladeStartedAt) / HalfFlight, 0f, 2f);
            float furthestX = bladeOriginX + BladeRange;
            float nextX = leg < 1f
                ? Mathf.Lerp(bladeOriginX, furthestX, leg)
                : Mathf.Lerp(furthestX, runner.TrackX + 0.45f, leg - 1f);
            var next = new Vector3(nextX, bladeHeight, 0f);
            int count = Physics.OverlapCapsuleNonAlloc(bladePosition, next, 0.28f, droneHits, targetMask,
                QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider hit = droneHits[i];
                if (hit.TryGetComponent(out DroneTarget target))
                {
                    Vector3 point = hit.bounds.center;
                    target.DisableTarget();
                    RunnerEffects.Burst(point, new Color(0.25f, 0.88f, 1f), 10, 4f, 0.08f);
                }
                else if (hit.TryGetComponent(out Mob mob) && mob.TryKill())
                {
                    Vector3 point = hit.bounds.center;
                    encounter?.AddMobKill(MobKind.Small);
                    RunnerEffects.Burst(point, new Color(1f, 0.55f, 0.3f), 10, 4f, 0.08f);
                    RunnerFeedback.Pickup(point);
                }
                else if (hit.TryGetComponent(out Dart dart))
                {
                    Vector3 point = hit.bounds.center;
                    dart.TryDestroy();
                    RunnerEffects.Burst(point, new Color(1f, 0.35f, 0.3f), 8, 3f, 0.08f);
                }
                else if (!bladeDamagedBoss && encounter != null && encounter.TryHit(hit, 1))
                {
                    bladeDamagedBoss = true;
                    if (encounter.BossHealth > 0)
                        RunnerFeedback.Hit(hit.bounds.center, false);
                }
            }

            if (runner.IsFlying)
            {
                CancelEffects();
                return;
            }

            bladePosition = next;
            bladeVisual.position = next;
            if (leg >= 2f)
            {
                BladeActive = false;
                bladeVisual.gameObject.SetActive(false);
                if (bladeTrail != null)
                    bladeTrail.emitting = false;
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
                droneHits, Quaternion.identity, targetMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                float x = droneHits[i].transform.position.x;
                if (x < origin || x > origin + PulseRange)
                    continue;
                if (droneHits[i].TryGetComponent(out DroneTarget target))
                {
                    Vector3 point = droneHits[i].bounds.center;
                    target.DisableTarget();
                    RunnerEffects.Burst(point, new Color(0.55f, 1f, 0.62f), 10, 4f, 0.08f);
                }
                else if (droneHits[i].TryGetComponent(out Mob mob) && mob.TryKill())
                {
                    Vector3 point = droneHits[i].bounds.center;
                    encounter?.AddMobKill(MobKind.Small);
                    RunnerEffects.Burst(point, new Color(1f, 0.55f, 0.3f), 10, 4f, 0.08f);
                }
                else if (encounter != null && encounter.TryHit(droneHits[i], 2))
                {
                    if (encounter.BossHealth > 0)
                        RunnerFeedback.Hit(droneHits[i].bounds.center, true);
                }
            }

            RunnerFeedback.Pulse();
            pulseEndsAt = Time.time + PulseSeconds;
            pulseVisual.position = center;
            pulseVisual.gameObject.SetActive(true);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsRunning)
                return;

            // Energy cells keep their priority: they refill the pulse meter.
            if (other.TryGetComponent(out EnergyCell cell))
            {
                Vector3 pickupPosition = cell.transform.position;
                if (!cell.TryCollect())
                    return;

                Energy = Mathf.Min(Energy + 1, EnergyCapacity);
                RunnerFeedback.Pickup(pickupPosition);
                return;
            }

            // Coins only add score; they never touch energy or the weapon cooldown.
            if (other.TryGetComponent(out Coin coin))
            {
                Vector3 coinPosition = coin.transform.position;
                if (!coin.TryCollect())
                    return;

                encounter?.AddCoin(CoinKind.Gold);
                RunnerFeedback.Pickup(coinPosition);
            }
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
            if (bladeTrail != null)
            {
                bladeTrail.emitting = false;
                bladeTrail.Clear();
            }
        }

        private void SetupBladeTrail()
        {
            if (bladeVisual == null)
                return;

            bladeTrail = bladeVisual.GetComponent<TrailRenderer>();
            if (bladeTrail == null)
                bladeTrail = bladeVisual.gameObject.AddComponent<TrailRenderer>();

            bladeTrail.time = 0.16f;
            bladeTrail.startWidth = 0.18f;
            bladeTrail.endWidth = 0f;
            bladeTrail.minVertexDistance = 0.05f;
            bladeTrail.alignment = LineAlignment.View;
            bladeTrail.textureMode = LineTextureMode.Stretch;
            bladeTrail.startColor = new Color(0.35f, 0.95f, 1f, 0.9f);
            bladeTrail.endColor = new Color(0.20f, 0.55f, 1f, 0f);
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
                bladeTrail.material = new Material(shader);
            bladeTrail.emitting = false;
        }
    }
}