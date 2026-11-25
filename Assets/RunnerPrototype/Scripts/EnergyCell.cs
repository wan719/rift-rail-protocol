using UnityEngine;

namespace RiftRail
{
    [RequireComponent(typeof(Collider))]
    public sealed class EnergyCell : MonoBehaviour
    {
        [SerializeField] private GameObject visuals;
        private Collider pickupZone;

        private void Awake() => pickupZone = GetComponent<Collider>();

        private void OnEnable()
        {
            pickupZone.enabled = true;
            visuals.SetActive(true);
        }

        public bool TryCollect()
        {
            if (!pickupZone.enabled)
                return false;

            pickupZone.enabled = false;
            visuals.SetActive(false);
            return true;
        }
    }
}
