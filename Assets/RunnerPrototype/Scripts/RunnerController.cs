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
        [SerializeField, Min(0.1f)] private float jumpSpeed = 8.5f;
        [SerializeField, Min(0.1f)] private float railGravity = 24f;
        [SerializeField, Min(0f)] private float flipDuration = 0.12f;
        [SerializeField, Min(0.1f)] private float slideDuration = 0.6f;
        [SerializeField, Min(1f)] private float slideSpeedMultiplier = 1.18f;
        [SerializeField, Range(0.3f, 0.9f)] private float slideHeight = 0.8f;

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
        private InputAction flipAction;
        private InputAction restartAction;
        private InputAction slideAction;
        private Vector3 startPosition;
        private bool underneath;
        private bool flipRequested;
        private float jumpDeadline;
        private bool animatingFlip;
        private bool sliding;
        private bool slideRequested;
        private float slideEndsAt;
        private float slideRequestDeadline;
        private float standingHeight;
        private Vector3 standingCenter;
        private float flipStartedAt;
        private float flipFromY;
        private Quaternion flipFromRotation;
        private float flightRemaining;
        private float flightLandingX;
        private Vector3 visualBaseScale;
        private float runCycle;
        private float landingSquash;

        public event Action<RunPhase> PhaseChanged;

        public RunPhase Phase { get; private set; }
        public string Failure { get; private set; }
        public bool IsUnderneath => underneath;
        public bool IsFlying { get; private set; }
        public bool IsSliding => sliding;
        public float RunSpeed => runSpeed;
        public float TrackY => body.position.y;
        public float TrackX => body.position.x;
        public int Distance => Mathf.Max(0, Mathf.FloorToInt(TrackX - startPosition.x));

        private Vector3 AwayFromRail => underneath ? Vector3.down : Vector3.up;
        private Quaternion SideRotation => underneath ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.identity;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            startPosition = body.position;
            standingHeight = capsule.height;
            standingCenter = capsule.center;
            visualBaseScale = visuals.localScale;
            RunnerAudio.Initialize();

            actions = inputActions.FindActionMap("Runner", throwIfNotFound: true);
            startAction = actions.FindAction("Start", throwIfNotFound: true);
            jumpAction = actions.FindAction("Jump", throwIfNotFound: true);
            flipAction = actions.FindAction("Flip", throwIfNotFound: true);
            restartAction = actions.FindAction("Restart", throwIfNotFound: true);
            slideAction = actions.FindAction("Slide", throwIfNotFound: true);
            ResetRun();
        }

        private void OnEnable()
        {
            startAction.performed += StartRun;
            jumpAction.performed += QueueJump;
            flipAction.performed += QueueFlip;
            restartAction.performed += RestartRun;
            slideAction.performed += QueueSlide;
            actions.Enable();
        }

        private void OnDisable()
        {
            actions.Disable();
            startAction.performed -= StartRun;
            jumpAction.performed -= QueueJump;
            flipAction.performed -= QueueFlip;
            restartAction.performed -= RestartRun;
            slideAction.performed -= QueueSlide;
        }

        private void StartRun(InputAction.CallbackContext _)
        {
            if (Phase != RunPhase.Ready)
                return;

            Phase = RunPhase.Running;
            body.isKinematic = false;
            body.linearVelocity = Vector3.right * runSpeed;
            PhaseChanged?.Invoke(Phase);
            RunnerFeedback.StartRun();
        }

        private void QueueJump(InputAction.CallbackContext _)
        {
            if (Phase == RunPhase.Running && !IsFlying)
                jumpDeadline = Time.time + 0.10f;
        }

        private void QueueFlip(InputAction.CallbackContext _)
        {
            if (Phase == RunPhase.Running && !IsFlying)
                flipRequested = true;
        }

        private void QueueSlide(InputAction.CallbackContext _)
        {
            if (Phase == RunPhase.Running && !IsFlying)
            {
                slideRequested = true;
                slideRequestDeadline = Time.time + 0.16f;
            }
        }

        private void RestartRun(InputAction.CallbackContext _) => ResetRun();

        private void ResetRun()
        {
            StopBody();
            IsFlying = false;
            sliding = false;
            slideRequested = false;
            slideEndsAt = 0f;
            slideRequestDeadline = 0f;
            RestoreStandingShape();
            body.position = startPosition;
            underneath = false;
            animatingFlip = false;
            visuals.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            flipRequested = false;
            jumpDeadline = float.NegativeInfinity;
            Failure = string.Empty;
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

            Vector3 away = AwayFromRail;
            if (Vector3.Dot(body.position, away) <= 0f)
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
                    slideVelocity.x = runSpeed * slideSpeedMultiplier;
                    slideVelocity.z = 0f;
                    body.linearVelocity = slideVelocity;
                    body.AddForce(-away * railGravity, ForceMode.Acceleration);
                    return;
                }
            }

            bool wantsSlide = slideRequested && Time.time <= slideRequestDeadline;
            slideRequested = false;
            if (wantsSlide && TryGetSupport(away, out _))
            {
                BeginSlide();
                Vector3 slideStart = body.linearVelocity;
                slideStart.x = runSpeed * slideSpeedMultiplier;
                slideStart.z = 0f;
                body.linearVelocity = slideStart;
                return;
            }

            bool wantsFlip = flipRequested;
            flipRequested = false;
            Vector3 velocity = body.linearVelocity;
            bool wantsJump = Time.time <= jumpDeadline;
            if ((wantsFlip || wantsJump) && TryGetSupport(away, out RaycastHit support))
            {
                if (wantsFlip && TryFlip(support))
                {
                    jumpDeadline = float.NegativeInfinity;
                    body.linearVelocity = Vector3.right * runSpeed;
                    return;
                }

                if (wantsJump)
                {
                    jumpDeadline = float.NegativeInfinity;
                    velocity.y = away.y * jumpSpeed;
                    RunnerFeedback.Jump();
                }
            }

            velocity.x = runSpeed;
            velocity.z = 0f;
            body.linearVelocity = velocity;
            body.AddForce(-away * railGravity, ForceMode.Acceleration);
        }

        public void FailBossAttack()
        {
            if (Phase == RunPhase.Running && !IsFlying)
                EndRun(RunPhase.Failed, "被轨道守卫击中");
        }

        public void BeginFlight(float duration)
        {
            StopBody();
            sliding = false;
            slideRequested = false;
            RestoreStandingShape();
            Vector3 position = body.position;
            flightLandingX = position.x + runSpeed * duration;
            flightRemaining = duration;
            IsFlying = true;
            runCycle = 0f;
            landingSquash = 0f;
            visuals.localScale = visualBaseScale;
            underneath = false;
            animatingFlip = false;
            flipRequested = false;
            jumpDeadline = float.NegativeInfinity;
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
                body.linearVelocity = Vector3.right * runSpeed;
                IsFlying = false;
                return;
            }

            Vector3 position = body.position;
            float vertical = jumpAction.IsPressed() ? 3f : -3f;
            float y = Mathf.Clamp(position.y + vertical * step, 1.6f, 4f);
            body.MovePosition(new Vector3(position.x + runSpeed * step, y, 0f));
        }

        private bool TryGetSupport(Vector3 away, out RaycastHit hit)
        {
            hit = default;
            if (Vector3.Dot(body.linearVelocity, away) > 0.05f)
                return false;

            float halfHeight = capsule.height * 0.5f;
            float probeRadius = capsule.radius * 0.8f;
            Vector3 foot = body.position + capsule.center - away * (halfHeight - capsule.radius);
            float reach = capsule.radius - probeRadius + 0.10f;
            return Physics.SphereCast(foot, probeRadius, -away, out hit, reach, railMask, QueryTriggerInteraction.Ignore)
                && Vector3.Dot(hit.normal, away) > 0.7f;
        }

        private bool TryFlip(RaycastHit support)
        {
            Bounds rail = support.collider.bounds;
            Vector3 destination = body.position;
            if (animatingFlip || sliding)
                return false;

            float halfHeight = capsule.height * 0.5f;
            float railFace = underneath ? rail.min.y : rail.max.y;
            const float contactTolerance = 0.012f;
            if (Mathf.Abs(destination.y - railFace) > halfHeight + contactTolerance)
                return false;

            if (destination.x <= rail.min.x || destination.x >= rail.max.x)
            {
                // At a shared edge, check for a joined rail on the other side of the seam.
                Vector3 probe = destination;
                probe.x += destination.x <= rail.min.x ? -0.04f : 0.04f;
                probe.y = railFace + 0.03f * AwayFromRail.y;
                if (!Physics.Raycast(probe, -AwayFromRail, 0.06f, railMask, QueryTriggerInteraction.Ignore))
                    return false;
            }

            const float clearance = 0.02f;
            destination.y = underneath ? rail.max.y + halfHeight + clearance : rail.min.y - halfHeight - clearance;
            Vector3 axis = Vector3.up * (halfHeight - capsule.radius);
            if (Physics.CheckCapsule(destination - axis, destination + axis, capsule.radius, obstacleMask,
                    QueryTriggerInteraction.Collide))
                return false;

            flipFromY = visuals.position.y;
            flipFromRotation = visuals.localRotation;
            flipStartedAt = Time.time;
            underneath = !underneath;
            body.position = destination;
            animatingFlip = flipDuration > 0f;
            if (!animatingFlip)
                visuals.SetLocalPositionAndRotation(Vector3.zero, SideRotation);
            RunnerFeedback.Flip();
            return true;
        }

        private void BeginSlide()
        {
            sliding = true;
            slideRequested = false;
            slideEndsAt = Time.time + slideDuration;

            float targetHeight = Mathf.Clamp(slideHeight, capsule.radius * 2f + 0.01f, standingHeight);
            float shift = (standingHeight - targetHeight) * 0.5f;
            capsule.height = targetHeight;
            capsule.center = standingCenter - AwayFromRail * shift;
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

        private void LateUpdate()
        {
            if (!animatingFlip)
            {
                AnimateVisuals();
                return;
            }

            float progress = Mathf.Clamp01((Time.time - flipStartedAt) / flipDuration);
            if (progress >= 1f)
            {
                animatingFlip = false;
                visuals.SetLocalPositionAndRotation(Vector3.zero, SideRotation);
                return;
            }

            float worldY = Mathf.SmoothStep(flipFromY, transform.position.y, progress);
            float cameraSide = -1.1f * Mathf.Sin(Mathf.PI * progress);
            Quaternion rotation = Quaternion.Slerp(flipFromRotation, SideRotation, progress);
            visuals.SetLocalPositionAndRotation(new Vector3(0f, worldY - transform.position.y, cameraSide), rotation);
        }

        private void AnimateVisuals()
        {
            if (visuals == null || Phase != RunPhase.Running)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            if (IsFlying)
            {
                runCycle += dt * 4f;
                float bob = Mathf.Sin(runCycle) * 0.05f;
                visuals.SetLocalPositionAndRotation(new Vector3(0f, bob, 0f), Quaternion.Euler(0f, 0f, -9f));
                visuals.localScale = visualBaseScale;
                return;
            }

            if (sliding)
            {
                runCycle += dt * 12f;
                float skid = Mathf.Sin(runCycle) * 0.015f;
                visuals.SetLocalPositionAndRotation(new Vector3(0f, skid, 0f), Quaternion.Euler(0f, 0f, -76f));
                visuals.localScale = new Vector3(visualBaseScale.x * 1.35f,
                    visualBaseScale.y * 0.34f, visualBaseScale.z);
                return;
            }

            float vertical = body.linearVelocity.y;
            if (vertical < -5f)
                landingSquash = Mathf.Min(1f, landingSquash + dt * 8f);
            else
                landingSquash = Mathf.Max(0f, landingSquash - dt * 5f);

            runCycle += dt * runSpeed * 2.1f;
            float bounce = Mathf.Abs(Mathf.Sin(runCycle)) * 0.035f;
            float air = Mathf.Clamp(vertical / Mathf.Max(0.01f, jumpSpeed), -1f, 1f);
            float lift = air > 0f ? air * 0.06f : 0f;
            float lean = -5f - air * 4f;
            visuals.SetLocalPositionAndRotation(new Vector3(0f, bounce + lift, 0f),
                Quaternion.Euler(0f, 0f, lean));
            visuals.localScale = new Vector3(visualBaseScale.x * (1f + landingSquash * 0.05f),
                visualBaseScale.y * (1f - landingSquash * 0.09f), visualBaseScale.z);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Phase != RunPhase.Running || IsFlying)
                return;

            if (other == goal)
            {
                EndRun(RunPhase.Complete, string.Empty);
                return;
            }

            if ((obstacleMask.value & (1 << other.gameObject.layer)) == 0)
                return;

            bool lowBarrier = other.GetComponentInParent<LowBarrier>() != null;
            if (lowBarrier)
            {
                if (sliding)
                    return;

                EndRun(RunPhase.Failed, "撞上低杆");
                return;
            }

            EndRun(RunPhase.Failed, other.TryGetComponent<DroneTarget>(out _)
                ? "撞上无人机" : "撞上障碍");
        }

        private void OnTriggerStay(Collider other)
        {
            if (Phase != RunPhase.Running || IsFlying || sliding)
                return;

            if ((obstacleMask.value & (1 << other.gameObject.layer)) != 0 &&
                other.GetComponentInParent<LowBarrier>() != null)
                EndRun(RunPhase.Failed, "撞上低杆");
        }

        private void EndRun(RunPhase phase, string reason)
        {
            Phase = phase;
            Failure = reason;
            sliding = false;
            slideRequested = false;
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
