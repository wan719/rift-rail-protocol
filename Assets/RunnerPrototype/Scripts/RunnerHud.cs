using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    public sealed class RunnerHud : MonoBehaviour
    {
        [SerializeField] private RunnerController runner;
        [SerializeField] private EndlessTrack endlessTrack;
        [SerializeField] private Text distanceLabel;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailLabel;
        [SerializeField] private Text actionLabel;

        private int shownDistance = -1;
        private RunnerController.RunPhase? shownPhase;

        private void LateUpdate()
        {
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
                    actionLabel.text = "R   RESTART";
                    break;
            }
        }
    }
}
