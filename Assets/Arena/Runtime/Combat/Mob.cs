using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 小妖：路边可被回旋刃/脉冲打死的小怪，只给杀怪分，不撞人（先做计分，威胁留到弹幕那一步）。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class Mob : MonoBehaviour
    {
        private Collider hitbox;
        private GameObject visuals;
        private bool dead;

        private void Awake() => hitbox = GetComponent<Collider>();

        public void SetVisuals(GameObject mobVisuals) => visuals = mobVisuals;

        public bool TryKill()
        {
            if (dead)
                return false;

            dead = true;
            if (hitbox != null)
                hitbox.enabled = false;
            if (visuals != null)
                visuals.SetActive(false);
            return true;
        }
    }
}
