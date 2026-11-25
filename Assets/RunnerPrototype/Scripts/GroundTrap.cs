using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// A ground-level hazard. The runner either jumps over it or slides under it;
    /// the collider is a trigger so touching it ends the run instead of blocking movement.
    /// </summary>
    public sealed class GroundTrap : MonoBehaviour
    {
        public enum TrapKind { Spikes, LowBlade, Saw }

        public TrapKind Kind { get; private set; }
        public string Failure { get; private set; }
        public bool SlidePasses => Kind == TrapKind.LowBlade;

        public void Configure(TrapKind kind, string failure)
        {
            Kind = kind;
            Failure = failure;
            name = kind.ToString();
        }
    }
}
