using UnityEngine;

namespace RiftRail
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class RailPulseGate : MonoBehaviour
    {
        private RunnerController runner;
        private BoxCollider hitbox;
        private Transform warning;
        private Vector3 armedPosition;
        private float travel;

        public void Configure(RunnerController owner, Transform warningStrip, float retractAlongY)
        {
            runner = owner;
            hitbox = GetComponent<BoxCollider>();
            warning = warningStrip;
            armedPosition = transform.localPosition;
            travel = retractAlongY;
            ResetGate();
        }

        private void OnEnable()
        {
            if (hitbox != null)
                ResetGate();
        }

        private void FixedUpdate()
        {
            if (runner == null || runner.Phase != RunnerController.RunPhase.Running || runner.IsFlying)
                return;

            float distance = transform.position.x - runner.TrackX;
            warning.gameObject.SetActive(distance < 8f && distance > 3f);
            SetExtension(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, 3f, distance)));
        }

        private void ResetGate()
        {
            warning.gameObject.SetActive(false);
            SetExtension(0f);
        }

        private void SetExtension(float extension)
        {
            transform.localPosition = armedPosition + Vector3.up * (travel * (1f - extension));
            hitbox.enabled = extension >= 0.85f;
        }
    }
}
