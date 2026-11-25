using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    public sealed class RunnerHud : MonoBehaviour
    {
        [SerializeField] private RunnerController runner;
        [SerializeField] private EndlessTrack endlessTrack;
        [SerializeField] private Text distanceLabel;
        [SerializeField] private RunnerCombat combat;
        [SerializeField] private Text combatLabel;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailLabel;
        [SerializeField] private Text actionLabel;

        [SerializeField] private RailBossEncounter encounter;
        [SerializeField] private Text scoreLabel;
        [SerializeField] private GameObject encounterPanel;
        [SerializeField] private Text encounterLabel;
        [SerializeField] private GameObject healthBar;
        [SerializeField] private RectTransform healthFill;

        private int shownScore = -1;
        private int shownDistance = -1;
        private int shownEnergy = -1;
        private int shownCooldown = -1;
        private RunnerController.RunPhase? shownPhase;

        private void UpdateCombat()
        {
            if (combat == null)
                return;

            int energy = combat.Energy;
            int cooldown = Mathf.CeilToInt(combat.WeaponCooldown * 10f);
            if (energy == shownEnergy && cooldown == shownCooldown)
                return;

            shownEnergy = energy;
            shownCooldown = cooldown;
            string blade = cooldown == 0 ? "READY" : $"{cooldown / 10f:0.0}s";
            string pulse = energy == RunnerCombat.EnergyCapacity ? "READY" : $"{energy}/{RunnerCombat.EnergyCapacity}";
            combatLabel.text = $"J  BLADE {blade}    /    K  PULSE {pulse}";
        }

        private void UpdateEncounter()
        {
            if (encounter == null)
                return;

            int score = encounter.Score;
            if (score != shownScore)
            {
                shownScore = score;
                scoreLabel.text = $"SCORE   {score:N0}";
            }

            bool fighting = encounter.State == RailBossEncounter.EncounterState.Boss;
            bool flying = encounter.State == RailBossEncounter.EncounterState.Flight;
            encounterPanel.SetActive(fighting || flying);
            healthBar.SetActive(fighting);
            if (fighting)
            {
                healthFill.anchorMax = new Vector2(encounter.BossHealth / 3f, 1f);
                string hint = encounter.WeakPointOpen ? "WEAK POINT OPEN" :
                    encounter.AttacksUpper ? "UPPER SWEEP" : "LOWER SWEEP";
                encounterLabel.text = $"GUARDIAN   {encounter.Remaining:0.0}s   /   {hint}";
            }
            else if (flying)
            {
                encounterLabel.text = "BONUS FLIGHT   /   HOLD SPACE TO RISE";
            }
        }

        private void LateUpdate()
        {
            UpdateCombat();
            UpdateEncounter();
            int distance = runner.Distance;
            if (distance != shownDistance)
            {
                shownDistance = distance;
                distanceLabel.text = $"DISTANCE   {distance:000} m";
            }

            var phase = runner.Phase;
            if (phase == shownPhase)
                return;

            shownPhase = phase;
            resultPanel.SetActive(phase != RunnerController.RunPhase.Running);
            switch (phase)
            {
                case RunnerController.RunPhase.Ready:
                    titleLabel.text = "RIFT RAIL PROTOCOL";
                    detailLabel.text = endlessTrack == null
                        ? "Jump the gaps. Switch sides to dodge the barriers."
                        : $"Endless track   /   Best {endlessTrack.BestDistance} m";
                    actionLabel.text = "ENTER   START RUN";
                    break;

                case RunnerController.RunPhase.Complete:
                    titleLabel.text = "RUN COMPLETE";
                    detailLabel.text = $"Track cleared   /   {distance} m";
                    actionLabel.text = "R   RESTART";
                    break;

                case RunnerController.RunPhase.Failed:
                    titleLabel.text = "RUN ENDED";
                    detailLabel.text = endlessTrack == null
                        ? $"{runner.Failure}   /   {distance} m"
                        : $"{runner.Failure}   /   {distance} m   /   Best {endlessTrack.BestDistance} m";
                    if (encounter != null)
                        titleLabel.text = $"RUN ENDED   /   {encounter.Score:N0} POINTS";
                    actionLabel.text = "R   RESTART";
                    break;
            }
        }
    }
}
