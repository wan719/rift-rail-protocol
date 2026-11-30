using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 红色旋转飞镖：照原作的弹幕，成排从前方飞来，碰到扣一格生命，可以被回旋刃打掉。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class Dart : MonoBehaviour
    {
        private float speed = 9f;
        private float spin = 900f;
        private float life = 8f;
        private bool spent;

        public void Launch(float dartSpeed, float spinSpeed)
        {
            speed = dartSpeed;
            spin = spinSpeed;
            life = 8f;
            spent = false;
        }

        private void Update()
        {
            transform.position += Vector3.left * (speed * Time.deltaTime);
            transform.Rotate(0f, 0f, spin * Time.deltaTime);
            life -= Time.deltaTime;
            if (life <= 0f)
                Destroy(gameObject);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (spent)
                return;

            var runner = other.GetComponentInParent<RunnerController>();
            if (runner != null)
            {
                if (runner.Phase == RunnerController.RunPhase.Running)
                {
                    runner.TakeHit("被飞镖击中");
                    spent = true;
                    Destroy(gameObject);
                }
                return;
            }

            if (other.GetComponentInParent<GroundTrap>() != null)
                return;
        }

        /// <summary>被回旋刃/脉冲打掉。</summary>
        public bool TryDestroy()
        {
            if (spent)
                return false;
            spent = true;
            Destroy(gameObject);
            return true;
        }
    }
}
