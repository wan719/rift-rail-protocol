using UnityEngine;

namespace RiftRail
{
    [RequireComponent(typeof(Collider))]
    public sealed class EnergyCell : MonoBehaviour
    {
        [SerializeField] private GameObject visuals;
        private Collider pickupZone;

        private void Awake()
        {
            pickupZone = GetComponent<Collider>();
            if (visuals == null)
                visuals = gameObject;
        }

        private void OnEnable()
        {
            pickupZone.enabled = true;
            if (visuals != null)
                visuals.SetActive(true);
        }

        public void SetVisuals(GameObject value) => visuals = value;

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
