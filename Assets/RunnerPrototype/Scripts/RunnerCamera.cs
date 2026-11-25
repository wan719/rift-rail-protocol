using UnityEngine;

namespace RiftRail
{
    public sealed class RunnerCamera : MonoBehaviour
    {
        [SerializeField] private Transform runner;
        [SerializeField, Min(0f)] private float lookAhead = 3.5f;

        private void LateUpdate()
        {
            Vector3 view = transform.position;
            view.x = runner.position.x + lookAhead;
            transform.position = view;
        }
    }
}
