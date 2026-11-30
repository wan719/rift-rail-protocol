using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// A score pickup that sits above the charge lane. Like the energy cell it
    /// is built at runtime and pooled with its route segment, so every enable
    /// has to restore the trigger and the visual.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class Coin : MonoBehaviour
    {
        [SerializeField, Min(1)] private int value = 10;

        private Collider pickupZone;
        private Transform visual;
        private bool collected;

        public int Value => value;

        private void Awake()
        {
            pickupZone = GetComponent<Collider>();
        }

        private void OnEnable()
        {
            collected = false;
            if (pickupZone == null)
                pickupZone = GetComponent<Collider>();
            pickupZone.enabled = true;
            if (visual != null)
                visual.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (visual != null && visual.gameObject.activeSelf)
                visual.Rotate(0f, 180f * Time.deltaTime, 0f, Space.Self);
        }

        public void Configure(int coinValue) => value = coinValue;

        public void SetVisual(Transform coinVisual) => visual = coinVisual;

        public bool TryCollect()
        {
            if (collected || pickupZone == null || !pickupZone.enabled)
                return false;

            collected = true;
            pickupZone.enabled = false;
            if (visual != null)
                visual.gameObject.SetActive(false);
            return true;
        }
    }
}
