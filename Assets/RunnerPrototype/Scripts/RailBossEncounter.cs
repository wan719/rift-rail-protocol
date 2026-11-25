using System.Collections.Generic;
using UnityEngine;

namespace RiftRail
{
    public sealed class RailBossEncounter : MonoBehaviour
    {
        public enum EncounterState { Waiting, Boss, Flight, Resumed }

        private const float TriggerX = 170f;
        private const float WarningDuration = 1.2f;
        private const float SweepDuration = 0.3f;
        private const float RoundDuration = 4.2f;
        private const float BossDuration = 12.6f;
        private const float FlightDuration = 6f;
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

        private readonly List<GameObject> pickups = new();
        private float elapsed;

        public EncounterState State { get; private set; }
        public int BossHealth { get; private set; }
        public int Round { get; private set; }
        public bool WeakPointOpen => State == EncounterState.Boss && weakPoint.enabled;
        public bool AttacksUpper => Round % 2 == 0;
        public float Remaining => Mathf.Max(0f, BossDuration - elapsed);
        public int DamageScore { get; private set; }
        public int KillScore { get; private set; }
        public int TimeScore { get; private set; }
        public int FlightScore { get; private set; }
        public int Score => runner.Distance + DamageScore + KillScore + TimeScore + FlightScore;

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
                elapsed = 0f;
                Round = 0;
                BossHealth = 0;
                DamageScore = KillScore = TimeScore = FlightScore = 0;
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
                case EncounterState.Waiting when runner.TrackX >= TriggerX:
                    State = EncounterState.Boss;
                    BossHealth = 3;
                    elapsed = 0f;
                    ShowBossPhase();
                    break;
                case EncounterState.Boss:
                    elapsed += Time.fixedDeltaTime;
                    if (elapsed >= BossDuration - 0.0001f)
                    {
                        elapsed = BossDuration;
                        BeginBonusFlight();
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
                        State = EncounterState.Resumed;
                    }
                    break;
            }
        }

        private void ShowBossPhase()
        {
            Round = Mathf.Min(2, Mathf.FloorToInt((elapsed + 0.0001f) / RoundDuration));
            float timeInRound = elapsed - Round * RoundDuration;
            bool warning = timeInRound < WarningDuration;
            bool sweeping = !warning && timeInRound < WarningDuration + SweepDuration;
            float dangerY = AttacksUpper ? 1f : -1f;
            Vector3 runnerLine = new Vector3(runner.TrackX, dangerY, 0f);

            guardian.transform.position = new Vector3(runner.TrackX + 5.5f, 0f, 0f);
            guardian.SetActive(true);
            weakPoint.transform.localPosition = new Vector3(-0.68f, -dangerY, 0f);
            weakPoint.gameObject.SetActive(!warning && !sweeping);
            weakPoint.enabled = !warning && !sweeping;
            warningLine.transform.position = runnerLine;
            sweepLine.transform.position = runnerLine;
            warningLine.SetActive(warning);
            sweepLine.SetActive(sweeping);

            if (sweeping && runner.IsUnderneath != AttacksUpper)
                runner.FailBossAttack();
        }

        public bool TryHit(Collider target, int damage)
        {
            if (target != weakPoint || !WeakPointOpen || Remaining <= 0f)
                return false;

            int applied = Mathf.Min(damage, BossHealth);
            BossHealth -= applied;
            DamageScore += applied * 100;
            if (BossHealth == 0)
            {
                KillScore = 300;
                TimeScore = Mathf.FloorToInt(Remaining * 40f);
                BeginBonusFlight();
            }
            return true;
        }

        private void BeginBonusFlight()
        {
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
                }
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
