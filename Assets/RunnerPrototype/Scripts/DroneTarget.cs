using UnityEngine;

namespace RiftRail
{
    [RequireComponent(typeof(Collider))]
    public sealed class DroneTarget : MonoBehaviour
    {
        [SerializeField] private GameObject visuals;
        private Collider hitbox;

        private void Awake() => hitbox = GetComponent<Collider>();

        private void OnEnable()
        {
            hitbox.enabled = true;
            visuals.SetActive(true);
        }

        public void DisableTarget()
        {
            if (!hitbox.enabled)
                return;

            hitbox.enabled = false;
            visuals.SetActive(false);
        }
    }
}
