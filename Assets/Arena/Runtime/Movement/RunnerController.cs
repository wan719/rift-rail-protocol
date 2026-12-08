using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftRail
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class RunnerController : MonoBehaviour
    {
        public enum RunPhase { Ready, Running, Failed, Complete }

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float runSpeed = 6f;
        [SerializeField, Min(0.1f)] private float speedPerBoss = 0.5f;
        [SerializeField, Min(0.1f)] private float jumpSpeed = 8.5f;
        [SerializeField, Min(0.1f)] private float airJumpSpeed = 8.5f;
        [SerializeField, Min(1)] private int maxAirJumps = 1;
        [SerializeField, Min(0.1f)] private float railGravity = 24f;
        [SerializeField, Min(0.1f)] private float slideDuration = 0.6f;
        [SerializeField, Min(1f)] private float slideSpeedMultiplier = 1.18f;
        [SerializeField, Range(0.3f, 0.9f)] private float slideHeight = 0.8f;

        [Header("Health")]
        [SerializeField, Min(1)] private int maxHealth = 3;
        [SerializeField, Min(0f)] private float hitInvulnerability = 1.1f;

        [Header("Scene references")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private Transform visuals;
        [SerializeField] private LayerMask railMask;
        [SerializeField] private LayerMask obstacleMask;
        [SerializeField] private Collider goal;

        private Rigidbody body;
        private CapsuleCollider capsule;
        private InputActionMap actions;
        private InputAction startAction;
        private InputAction jumpAction;
        private InputAction restartAction;
        private InputAction slideAction;
        private InputAction ropeAction;
        private InputAction flightWalkAction;
        private Vector3 startPosition;
        private float jumpDeadline;
        private int airJumpsUsed;
        private float airJumpDeadline = float.NegativeInfinity;
        private float airFlipRemaining;
        private float uncountedDistance;
        private float? pausedDistance;
        private const float AirFlipDuration = 0.40f;
        private bool sliding;
        private bool slideRequested;
        private float slideEndsAt;
        private float slideStartedAt;
        private float slideRequestDeadline;
        private float standingHeight;
        private Vector3 standingCenter;
        private float flightRemaining;
        private float flightLandingX;
        private const float FlightWalkLimit = 1.05f;
        private const float FlightWalkSpeed = 2.7f;
        private const float FlightLandingTime = 0.42f;
        internal float FlightWalkOffset { get; private set; }
        internal float FlightWalkVelocity { get; private set; }
        private Vector3 visualBaseScale;
        private float runCycle;
        private float landingSquash;
        private RopeSpan rope;
        private float ropeCatchArmedUntil;
        private float ropeCatchRequestedUntil;
        private bool fastFallRequested;
        private bool dropFromRopeRequested;
        private bool jumpFromRopeRequested;
        private float ropeCooldownUntil;
        private bool ropeUnder;
        private bool ropeFlipActive;
        private float ropeFlipElapsed;
        private bool ropeFlipToUnder;
        private const float RopeFlipDuration = 0.12f;
        private float invulnerableUntil;
        private float ropeLandingUntil;
        private float ropeLandingX;
        private float guardUntil;

        public event Action<RunPhase> PhaseChanged;

        public RunPhase Phase { get; private set; }
        public string Failure { get; private set; }
        public bool IsFlying { get; private set; }
        public bool IsSliding => sliding;

        /// <summary>本次滑铲已经持续多久（秒），没在滑铲时是 0。</summary>
        public float SlideElapsed => sliding ? Mathf.Clamp(Time.time - slideStartedAt, 0f, slideDuration) : 0f;

        /// <summary>离滑铲结束还剩多久（秒），没在滑铲时是 0。视觉用它提前收势。</summary>
        public float SlideTimeRemaining => sliding ? Mathf.Max(0f, slideEndsAt - Time.time) : 0f;
        public float SlideProgress => sliding ? Mathf.Clamp01(SlideElapsed / slideDuration) : 1f;
        public bool IsOnRope => rope != null;

        /// <summary>是否倒挂在绳索下侧（含翻面过程中）。</summary>
        public bool IsUnderRope => rope != null && ropeUnder;

        /// <summary>翻面进度 0..1，没在翻面时是 0。视觉用它做 180° 转身。</summary>
        public float RopeFlipProgress => ropeFlipActive
            ? Mathf.Clamp01(ropeFlipElapsed / RopeFlipDuration)
            : 0f;

        /// <summary>下侧程度 0（绳上）..1（绳下），翻面时平滑过渡，供视觉判断倒挂。</summary>
        public float RopeUnderBlend
        {
            get
            {
                if (rope == null)
                    return 0f;
                if (!ropeFlipActive)
                    return ropeUnder ? 1f : 0f;

                return RopeSideAt(RopeFlipProgress);
            }
        }

        public float RopeVisualUnderBlend
        {
            get
            {
                if (!ropeFlipActive)
                    return RopeUnderBlend;

                float frameRemainder = Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime);
                return RopeSideAt(Mathf.Clamp01((ropeFlipElapsed + frameRemainder) / RopeFlipDuration));
            }
        }

        private float RopeSideAt(float progress)
        {
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            return ropeFlipToUnder ? eased : 1f - eased;
        }
        public int SpeedTier { get; private set; }
        public float RunSpeed => SpeedAtTier(SpeedTier);
        public float TrackStartX => body != null ? startPosition.x : transform.position.x;
        public float DistanceTrackOrigin => TrackStartX + uncountedDistance;
        internal float SpeedAtTier(int tier) => runSpeed + tier * Mathf.Max(0.1f, speedPerBoss);
        internal float SlideSpeedAtTier(int tier) => SpeedAtTier(tier) * slideSpeedMultiplier;

        internal void AdvanceSpeedTier() => SpeedTier++;
        public float VerticalSpeed => body.linearVelocity.y;
        public float AirFlipProgress => airFlipRemaining > 0f ? 1f - airFlipRemaining / AirFlipDuration : 1f;
        public float RopeSurfaceY => rope != null ? rope.SurfaceY : body.position.y;
        public float TrackY => body.position.y;
        public float TrackX => body.position.x;
        public int Distance => Mathf.Max(0, Mathf.FloorToInt(pausedDistance ?? (TrackX - DistanceTrackOrigin)));

        internal void PauseDistance(float milestone) => pausedDistance ??= Mathf.Max(milestone, TrackX - DistanceTrackOrigin);

        internal void ResumeDistance()
        {
            if (!pausedDistance.HasValue)
                return;
            uncountedDistance = TrackX - TrackStartX - pausedDistance.Value;
            pausedDistance = null;
        }
        public int AirJumpsRemaining => Mathf.Max(0, maxAirJumps - airJumpsUsed);
        public int Health { get; private set; }
        public int MaxHealth => maxHealth;
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        internal bool ControlsBlocked { get; set; }
        internal bool HasWindGuard => Time.time < guardUntil;

        internal void StartWindGuard(float duration) => guardUntil = Time.time + duration;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            startPosition = body.position;
            standingHeight = capsule.height;
            standingCenter = capsule.center;
            visualBaseScale = visuals.localScale;
            RunnerVisual.Attach(visuals);
            RunnerAudio.Initialize();

            actions = inputActions.FindActionMap("Runner", throwIfNotFound: true);
            startAction = actions.FindAction("Start", throwIfNotFound: true);
            jumpAction = actions.FindAction("Jump", throwIfNotFound: true);
            restartAction = actions.FindAction("Restart", throwIfNotFound: true);
            slideAction = actions.FindAction("Slide", throwIfNotFound: true);
            ropeAction = actions.FindAction("Rope", throwIfNotFound: true);
            flightWalkAction = actions.FindAction("FlightWalk", throwIfNotFound: true);
            ResetRun();
        }

        private void OnEnable()
        {
            startAction.performed += StartRun;
            jumpAction.performed += QueueJump;
            restartAction.performed += RestartRun;
            slideAction.performed += QueueSlide;
            ropeAction.performed += QueueRope;
            actions.Enable();
        }

        private void OnDisable()
        {
            actions.Disable();
            startAction.performed -= StartRun;
            jumpAction.performed -= QueueJump;
            restartAction.performed -= RestartRun;
            slideAction.performed -= QueueSlide;
            ropeAction.performed -= QueueRope;
        }

        private void StartRun(InputAction.CallbackContext _)
        {
            if (Phase != RunPhase.Ready || ControlsBlocked)
                return;

            Phase = RunPhase.Running;
            body.isKinematic = false;
            body.linearVelocity = Vector3.right * RunSpeed;
            PhaseChanged?.Invoke(Phase);
            RunnerFeedback.StartRun();
        }

        /// <summary>调试用：带 -autostart 启动编辑器时自动开跑，方便截图；不影响正常游玩。</summary>
        public void ForceStart() => StartRun(default);

        /// <summary>菜单里的「重新开始」：和按 R 走同一条重置路径。</summary>
        public void Restart() => ResetRun();

        private void Start()
        {
            if (Application.isBatchMode)
                return;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autostart") < 0)
                return;
            StartCoroutine(AutoStartRoutine());
        }

        private System.Collections.IEnumerator AutoStartRoutine()
        {
            yield return new WaitForSeconds(0.8f);
            ForceStart();

            // -startat <世界 X>：截图/验收时直接跳到指定位置，比如 Boss 面前。
            string[] args = System.Environment.GetCommandLineArgs();
            int index = System.Array.IndexOf(args, "-startat");
            if (index >= 0 && index + 1 < args.Length && float.TryParse(args[index + 1], out float startX))
            {
                // 分段前移，让路段生成器跟得上；一次跳 160 米会直接掉出已生成范围。
                while (body.position.x < startX)
                {
                    body.position = new Vector3(Mathf.Min(startX, body.position.x + 12f), body.position.y, 0f);
                    yield return null;
                }
            }

            // -freezeat <秒>：跑 N 秒后暂停时间，方便截 Boss 图。
            int freezeIndex = System.Array.IndexOf(args, "-freezeat");
            if (freezeIndex >= 0 && freezeIndex + 1 < args.Length
                && float.TryParse(args[freezeIndex + 1], out float freezeAt))
            {
                yield return new WaitForSeconds(freezeAt);
                Time.timeScale = 0f;
            }
        }

        private void QueueJump(InputAction.CallbackContext _)
        {
            if (Phase != RunPhase.Running || IsFlying || ControlsBlocked)
                return;

            if (rope != null)
            {
                if (!ropeFlipActive)
                    jumpFromRopeRequested = true;
                return;
            }

            if (TryGetSupport(out RaycastHit _))
            {
                jumpDeadline = Time.time + 0.10f;
                airJumpDeadline = float.NegativeInfinity;
                return;
            }

            if (airJumpsUsed < maxAirJumps)
            {
                jumpDeadline = float.NegativeInfinity;
                airJumpDeadline = Time.time + 0.12f;
            }
        }

        private void QueueSlide(InputAction.CallbackContext _)
        {
            if (Phase != RunPhase.Running || IsFlying || ControlsBlocked)
                return;

            if (rope != null)
            {
                // 绳上按 S：翻到绳下侧躲开绳上障碍；已经在绳下就不再翻。
                if (!ropeFlipActive && !ropeUnder)
                    BeginRopeFlip(true);
                return;
            }

            if (TryGetSupport(out RaycastHit _))
            {
                slideRequested = true;
                slideRequestDeadline = Time.time + 0.16f;
                return;
            }

            // NMD3 landing: press down in the air to fast-fall, then press up
            // near the rope to catch it. Down alone never attaches the runner.
            ropeCatchArmedUntil = Time.time + 0.60f;
            fastFallRequested = true;
        }

        private void QueueRope(InputAction.CallbackContext _)
        {
            if (Phase != RunPhase.Running || IsFlying || ControlsBlocked)
                return;

            if (rope != null)
            {
                // 绳下按 W：翻回绳上侧，躲开绳下障碍。
                if (!ropeFlipActive && ropeUnder)
                    BeginRopeFlip(false);
                return;
            }

            if (Time.time > ropeCatchArmedUntil || Time.time < ropeCooldownUntil)
                return;

            ropeCatchRequestedUntil = Time.time + 0.18f;
        }

        private void RestartRun(InputAction.CallbackContext _)
        {
            if (!ControlsBlocked)
                ResetRun();
        }

        private void ResetRun()
        {
            StopBody();
            SpeedTier = 0;
            uncountedDistance = 0f;
            pausedDistance = null;
            IsFlying = false;
            FlightWalkOffset = FlightWalkVelocity = 0f;
            sliding = false;
            slideRequested = false;
            slideEndsAt = 0f;
            slideRequestDeadline = 0f;
            rope = null;
            ropeUnder = false;
            ropeFlipActive = false;
            ropeCatchArmedUntil = float.NegativeInfinity;
            ropeCatchRequestedUntil = float.NegativeInfinity;
            fastFallRequested = false;
            ropeCooldownUntil = 0f;
            dropFromRopeRequested = false;
            jumpFromRopeRequested = false;
            RestoreStandingShape();
            body.position = startPosition;
            visuals.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            jumpDeadline = float.NegativeInfinity;
            airJumpsUsed = 0;
            airJumpDeadline = float.NegativeInfinity;
            airFlipRemaining = 0f;
            Failure = string.Empty;
            Health = maxHealth;
            invulnerableUntil = 0f;
            ropeLandingUntil = 0f;
            guardUntil = 0f;
            runCycle = 0f;
            landingSquash = 0f;
            visuals.localScale = visualBaseScale;
            Phase = RunPhase.Ready;
            PhaseChanged?.Invoke(Phase);
        }

        private void FixedUpdate()
        {
            if (Phase != RunPhase.Running)
                return;

            if (IsFlying)
            {
                AdvanceFlight();
                return;
            }

            if (rope != null)
            {
                AdvanceRope();
                return;
            }

            if (body.position.y < 0f)
            {
                EndRun(RunPhase.Failed, "掉下轨道");
                return;
            }

            if (sliding)
            {
                if (Time.time >= slideEndsAt)
                {
                    EndSlide();
                }
                else
                {
                    Vector3 slideVelocity = body.linearVelocity;
                    slideVelocity.x = RunSpeed * slideSpeedMultiplier;
                    slideVelocity.z = 0f;
                    body.linearVelocity = slideVelocity;
                    body.AddForce(Vector3.down * railGravity, ForceMode.Acceleration);
                    return;
                }
            }

            if (fastFallRequested)
            {
                fastFallRequested = false;
                Vector3 fall = body.linearVelocity;
                fall.y = Mathf.Min(fall.y, -9f);
                fall.z = 0f;
                body.linearVelocity = fall;
            }

            if (TryGrabRope())
                return;

            bool grounded = TryGetSupport(out RaycastHit support);
            if (grounded)
            {
                airJumpsUsed = 0;
                if (Time.time < ropeLandingUntil && body.position.x >= ropeLandingX)
                {
                    ropeLandingUntil = 0f;
                    RunnerFeedback.RopeLanded(new Vector3(body.position.x, support.point.y + 0.04f, 0f));
                }
            }

            bool wantsSlide = slideRequested && Time.time <= slideRequestDeadline;
            slideRequested = false;
            if (wantsSlide && TryGetSupport(out _))
            {
                BeginSlide();
                Vector3 slideStart = body.linearVelocity;
                slideStart.x = RunSpeed * slideSpeedMultiplier;
                slideStart.z = 0f;
                body.linearVelocity = slideStart;
                return;
            }

            Vector3 velocity = body.linearVelocity;
            bool wantsJump = Time.time <= jumpDeadline;
            if (wantsJump && grounded)
            {
                jumpDeadline = float.NegativeInfinity;
                velocity.y = jumpSpeed;
                airJumpsUsed = 0;
                airJumpDeadline = float.NegativeInfinity;
                RunnerFeedback.Jump();
            }
            else if (Time.time <= airJumpDeadline && !grounded && airJumpsUsed < maxAirJumps)
            {
                airJumpDeadline = float.NegativeInfinity;
                airJumpsUsed++;
                velocity.y = airJumpSpeed;
                airFlipRemaining = AirFlipDuration;
                RunnerFeedback.Jump();
            }

            velocity.x = RunSpeed;
            velocity.z = 0f;
            body.linearVelocity = velocity;
            body.AddForce(Vector3.down * railGravity, ForceMode.Acceleration);
        }

        public void FailBossAttack() => TakeHit("被轨道守卫击中");

        /// <summary>
        /// 受击：扣一格生命，进入短暂无敌；生命耗尽才结束本局。
        /// 陷阱、低杆、Boss 横扫都走这里，取代原来的一碰就死。
        /// </summary>
        public void TakeHit(string reason)
        {
            if (Phase != RunPhase.Running || IsFlying || Time.time < invulnerableUntil)
                return;

            if (HasWindGuard)
            {
                guardUntil = 0f;
                invulnerableUntil = Time.time + hitInvulnerability;
                RunnerEffects.Burst(transform.position, new Color(0.47f, 0.78f, 0.85f), 18, 4f);
                return;
            }

            Health = Mathf.Max(0, Health - 1);
            RunnerFeedback.Hit(transform.position, false);
            if (Health == 0)
            {
                EndRun(RunPhase.Failed, reason);
                return;
            }

            invulnerableUntil = Time.time + hitInvulnerability;
        }

        public void BeginFlight(float duration)
        {
            StopBody();
            sliding = false;
            slideRequested = false;
            rope = null;
            ropeLandingUntil = 0f;
            ropeCatchArmedUntil = float.NegativeInfinity;
            ropeCatchRequestedUntil = float.NegativeInfinity;
            fastFallRequested = false;
            RestoreStandingShape();
            Vector3 position = body.position;
            flightLandingX = position.x + RunSpeed * duration;
            flightRemaining = duration;
            FlightWalkOffset = FlightWalkVelocity = 0f;
            guardUntil = 0f;
            IsFlying = true;
            runCycle = 0f;
            landingSquash = 0f;
            visuals.localScale = visualBaseScale;
            jumpDeadline = float.NegativeInfinity;
            airJumpsUsed = 0;
            airJumpDeadline = float.NegativeInfinity;
            airFlipRemaining = 0f;
            visuals.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.position = new Vector3(position.x, 2.6f, 0f);
        }

        private void AdvanceFlight()
        {
            float step = Time.fixedDeltaTime;
            flightRemaining -= step;
            if (flightRemaining <= 0.0001f)
            {
                body.position = new Vector3(flightLandingX, startPosition.y, 0f);
                body.isKinematic = false;
                body.linearVelocity = Vector3.right * RunSpeed;
                IsFlying = false;
                FlightWalkOffset = FlightWalkVelocity = 0f;
                return;
            }

            Vector3 position = body.position;
            float input = flightWalkAction.ReadValue<float>();
            float targetOffset = Mathf.Clamp(FlightWalkOffset + input * FlightWalkSpeed * step, -FlightWalkLimit, FlightWalkLimit);
            bool landing = flightRemaining < FlightLandingTime;
            if (landing)
                targetOffset = 0f;

            float offset = Mathf.MoveTowards(FlightWalkOffset, targetOffset, FlightWalkSpeed * step);
            FlightWalkVelocity = (offset - FlightWalkOffset) / step;
            FlightWalkOffset = offset;
            float vertical = jumpAction.IsPressed() ? 3f : -3f;
            float y = landing
                ? Mathf.MoveTowards(position.y, startPosition.y, Mathf.Abs(position.y - startPosition.y) * step / (flightRemaining + step))
                : Mathf.Clamp(position.y + vertical * step, 1.6f, 4f);
            float deckX = flightLandingX - RunSpeed * flightRemaining;
            body.MovePosition(new Vector3(deckX + offset, y, 0f));
        }

        private bool TryGrabRope()
        {
            // 只有「从上方落到绳面」才自动挂上绳上侧；从下面穿过、刚离绳都不会被吸回去。
            if (Time.time < ropeCooldownUntil || ropeFlipActive || body.linearVelocity.y > 0.2f)
                return false;

            float footY = body.position.y - capsule.height * 0.5f;
            foreach (RopeSpan candidate in RopeSpan.Active)
            {
                if (candidate == null || !candidate.ContainsX(body.position.x))
                    continue;

                if (footY > candidate.SurfaceY + 0.50f || footY < candidate.SurfaceY - 0.15f)
                    continue;

                rope = candidate;
                ropeUnder = false;
                ropeFlipActive = false;
                sliding = false;
                slideRequested = false;
                RestoreStandingShape();
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = new Vector3(body.position.x, RopeStandY(candidate), 0f);
                jumpDeadline = float.NegativeInfinity;
                airJumpsUsed = 0;
                airJumpDeadline = float.NegativeInfinity;
                airFlipRemaining = 0f;
                ropeCatchArmedUntil = float.NegativeInfinity;
                ropeCatchRequestedUntil = float.NegativeInfinity;
                fastFallRequested = false;
                dropFromRopeRequested = false;
                jumpFromRopeRequested = false;
                return true;
            }

            return false;
        }

        private void BeginRopeFlip(bool toUnder)
        {
            if (rope == null || ropeFlipActive)
                return;

            ropeFlipActive = true;
            ropeFlipElapsed = 0f;
            ropeFlipToUnder = toUnder;
            ropeCatchArmedUntil = float.NegativeInfinity;
            ropeCatchRequestedUntil = float.NegativeInfinity;
        }

        private void AdvanceRope()
        {
            if (rope == null)
                return;

            float step = Time.fixedDeltaTime;

            // 翻面 0.12 秒：继续向前，身体在绳上/绳下两个高度之间过渡，碰撞照常判定。
            if (ropeFlipActive)
            {
                ropeFlipElapsed += step;
                float t = Mathf.Clamp01(ropeFlipElapsed / RopeFlipDuration);
                float eased = Mathf.SmoothStep(0f, 1f, t);
                float from = ropeUnder ? rope.StandYUnder(capsule.height) : rope.StandYAbove(capsule.height);
                float to = ropeFlipToUnder ? rope.StandYUnder(capsule.height) : rope.StandYAbove(capsule.height);
                float flipX = body.position.x + RunSpeed * step;

                if (!rope.ContainsX(flipX))
                {
                    ropeFlipActive = false;
                    LeaveRope(0f, atFarEnd: true);
                    return;
                }

                body.MovePosition(new Vector3(flipX, Mathf.Lerp(from, to, eased), 0f));
                CheckRopeBlockers(flipX);
                if (t >= 1f)
                {
                    ropeFlipActive = false;
                    ropeUnder = ropeFlipToUnder;
                }
                return;
            }

            if (jumpFromRopeRequested)
            {
                jumpFromRopeRequested = false;
                // 绳上侧按空格跳离；绳下侧按空格松手下落。
                bool dangling = ropeUnder;
                LeaveRope(dangling ? -1.5f : jumpSpeed);
                if (!dangling)
                    RunnerFeedback.Jump();
                return;
            }

            if (dropFromRopeRequested)
            {
                dropFromRopeRequested = false;
                LeaveRope(-1.5f);
                return;
            }

            float x = body.position.x + RunSpeed * Time.fixedDeltaTime;
            if (!rope.ContainsX(x))
            {
                LeaveRope(0f, atFarEnd: true);
                return;
            }

            body.MovePosition(new Vector3(x, RopeStandY(rope), 0f));
            CheckRopeBlockers(x);
        }

        /// <summary>绳子两侧各有一个障碍：站错侧就会吃伤害。</summary>
        private void CheckRopeBlockers(float x)
        {
            if (rope == null)
                return;
            if (rope.TryHitBlocker(x, ropeUnder, out string failure))
                TakeHit(failure);
        }

        private float RopeStandY(RopeSpan span) => ropeUnder
            ? span.StandYUnder(capsule.height)
            : span.StandYAbove(capsule.height);

        private void LeaveRope(float verticalSpeed, bool atFarEnd = false)
        {
            ropeLandingUntil = atFarEnd ? Time.time + 0.3f : 0f;
            if (atFarEnd)
                ropeLandingX = rope.EndX;
            ropeCooldownUntil = Time.time + 0.4f;
            rope = null;
            ropeUnder = false;
            ropeFlipActive = false;
            body.linearVelocity = new Vector3(RunSpeed, verticalSpeed, 0f);
            airJumpsUsed = 0;
            airJumpDeadline = float.NegativeInfinity;
            airFlipRemaining = 0f;
            ropeCooldownUntil = Time.time + 0.25f;
            ropeCatchArmedUntil = float.NegativeInfinity;
            ropeCatchRequestedUntil = float.NegativeInfinity;
            fastFallRequested = false;
            dropFromRopeRequested = false;
            jumpFromRopeRequested = false;
        }

        /// <summary>脚下有没有可站的东西（给视觉层判断空中/落地）。</summary>
        public bool IsGrounded => TryGetSupport(out RaycastHit _);

        private bool TryGetSupport(out RaycastHit hit)
        {
            hit = default;
            if (body.linearVelocity.y > 0.05f)
                return false;

            float halfHeight = capsule.height * 0.5f;
            float probeRadius = capsule.radius * 0.8f;
            Vector3 foot = body.position + capsule.center - Vector3.up * (halfHeight - capsule.radius);
            float reach = capsule.radius - probeRadius + 0.10f;
            return Physics.SphereCast(foot, probeRadius, Vector3.down, out hit, reach, railMask,
                       QueryTriggerInteraction.Ignore)
                   && Vector3.Dot(hit.normal, Vector3.up) > 0.7f;
        }

        private void BeginSlide()
        {
            sliding = true;
            slideRequested = false;
            slideStartedAt = Time.time;
            slideEndsAt = Time.time + slideDuration;
            ropeCatchArmedUntil = float.NegativeInfinity;
            ropeCatchRequestedUntil = float.NegativeInfinity;
            fastFallRequested = false;

            float targetHeight = Mathf.Clamp(slideHeight, capsule.radius * 2f + 0.01f, standingHeight);
            float shift = (standingHeight - targetHeight) * 0.5f;
            capsule.height = targetHeight;
            capsule.center = standingCenter - Vector3.up * shift;
        }

        private void EndSlide()
        {
            sliding = false;
            RestoreStandingShape();
        }

        private void RestoreStandingShape()
        {
            if (capsule == null || standingHeight <= 0f)
                return;

            capsule.height = standingHeight;
            capsule.center = standingCenter;
        }

        private void LateUpdate() => AnimateVisuals();

        private void AnimateVisuals()
        {
            if (visuals == null || Phase != RunPhase.Running)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            if (airFlipRemaining > 0f)
                airFlipRemaining = Mathf.Max(0f, airFlipRemaining - dt);

            if (IsFlying)
            {
                float targetTilt = Mathf.Abs(FlightWalkVelocity) > 0.1f ? -5f * Mathf.Sign(FlightWalkVelocity) : 0f;
                Quaternion tilt = Quaternion.RotateTowards(visuals.localRotation, Quaternion.Euler(0f, 0f, targetTilt), 80f * dt);
                visuals.SetLocalPositionAndRotation(Vector3.zero, tilt);
                visuals.localScale = visualBaseScale;
                return;
            }

            if (sliding)
            {
                // 姿态（后仰、下沉、收腿）全部交给 RunnerVisual；这里只留一点贴地摩擦的抖动，
                // 不再整体旋转/压扁，避免和关节姿势叠成翻倒、变扁或穿轨。
                runCycle += dt * 12f;
                float skid = Mathf.Sin(runCycle) * 0.008f;
                visuals.SetLocalPositionAndRotation(new Vector3(skid, 0f, 0f), Quaternion.identity);
                visuals.localScale = visualBaseScale;
                return;
            }

            float vertical = body.linearVelocity.y;
            if (vertical < -5f)
                landingSquash = Mathf.Min(1f, landingSquash + dt * 8f);
            else
                landingSquash = Mathf.Max(0f, landingSquash - dt * 5f);

            runCycle += dt * RunSpeed * 2.1f;
            float bounce = Mathf.Abs(Mathf.Sin(runCycle)) * 0.035f;
            float air = Mathf.Clamp(vertical / Mathf.Max(0.01f, jumpSpeed), -1f, 1f);
            float lift = air > 0f ? air * 0.06f : 0f;
            float lean = -5f - air * 4f;
            float spin = airFlipRemaining > 0f ? -360f * (1f - airFlipRemaining / AirFlipDuration) : 0f;
            visuals.SetLocalPositionAndRotation(new Vector3(0f, bounce + lift, 0f),
                Quaternion.Euler(0f, 0f, lean + spin));
            visuals.localScale = new Vector3(visualBaseScale.x * (1f + landingSquash * 0.05f),
                visualBaseScale.y * (1f - landingSquash * 0.09f), visualBaseScale.z);
        }

        private void OnTriggerEnter(Collider other)
        {
            // 绳上/绳下也要吃碰撞：双面绳索两侧各有一个障碍。
            if (Phase != RunPhase.Running || IsFlying)
                return;

            if (other == goal)
            {
                EndRun(RunPhase.Complete, string.Empty);
                return;
            }

            if ((obstacleMask.value & (1 << other.gameObject.layer)) == 0)
                return;

            GroundTrap trap = other.GetComponentInParent<GroundTrap>();
            if (trap != null)
            {
                if (trap.SlidePasses && sliding)
                    return;

                TakeHit(trap.Failure);
                return;
            }

            LowBarrier lowBarrier = other.GetComponentInParent<LowBarrier>();
            if (lowBarrier != null)
            {
                if (sliding)
                    return;

                TakeHit("撞上低杆");
                return;
            }

            TakeHit(other.TryGetComponent<DroneTarget>(out _) ? "撞上无人机" : "撞上障碍");
        }

        private void OnTriggerStay(Collider other)
        {
            if (Phase != RunPhase.Running || IsFlying || sliding)
                return;

            if ((obstacleMask.value & (1 << other.gameObject.layer)) == 0)
                return;

            GroundTrap trap = other.GetComponentInParent<GroundTrap>();
            if (trap != null && trap.SlidePasses)
            {
                TakeHit(trap.Failure);
                return;
            }

            if (other.GetComponentInParent<LowBarrier>() != null)
                TakeHit("撞上低杆");
        }

        private void EndRun(RunPhase phase, string reason)
        {
            Phase = phase;
            Failure = reason;
            sliding = false;
            slideRequested = false;
            rope = null;
            ropeCatchArmedUntil = float.NegativeInfinity;
            ropeCatchRequestedUntil = float.NegativeInfinity;
            fastFallRequested = false;
            RestoreStandingShape();
            StopBody();
            if (phase == RunPhase.Failed)
                RunnerFeedback.Fail();
            PhaseChanged?.Invoke(Phase);
        }

        private void StopBody()
        {
            if (body.isKinematic)
                return;

            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
        }
    }
}
