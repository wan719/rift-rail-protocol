using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// One place for the "juice" calls: sound, camera shake, sparks and screen colour.
    /// Gameplay scripts stay readable because they only say what happened, not how it feels.
    /// </summary>
    public static class RunnerFeedback
    {
        private static readonly Color Cyan = new Color(0.25f, 0.88f, 1f);
        private static readonly Color Gold = new Color(1f, 0.72f, 0.24f);
        private static readonly Color Red = new Color(1f, 0.16f, 0.2f);
        private static readonly Color Green = new Color(0.55f, 1f, 0.62f);

        public static void StartRun()
        {
            RunnerAudio.StartRun();
            RunnerScreenFlash.Flash(Cyan, 0.30f, 0.12f);
            Shake(0.05f, 0.12f);
        }

        public static void Jump()
        {
            RunnerAudio.Jump();
        }

        public static void Flip()
        {
            RunnerAudio.Flip();
            Shake(0.055f, 0.10f);
        }

        public static void RopeLanded(Vector3 position)
        {
            RunnerAudio.RopeLanded();
            RunnerEffects.Burst(position, Cyan, 12, 2.6f, 0.075f);
        }

        public static void Blade()
        {
            RunnerAudio.Blade();
            Shake(0.045f, 0.09f);
        }

        public static void Pulse()
        {
            RunnerAudio.Pulse();
            Shake(0.20f, 0.22f);
            RunnerScreenFlash.Flash(Cyan, 0.16f, 0.14f);
        }

        public static void Pickup(Vector3 position)
        {
            RunnerAudio.Pickup();
            RunnerEffects.Burst(position, Green, 8, 3.2f, 0.09f);
        }

        public static void Hit(Vector3 position, bool heavy)
        {
            RunnerAudio.Hit();
            RunnerEffects.Burst(position, heavy ? Gold : Cyan, heavy ? 26 : 16, heavy ? 7.5f : 5f,
                heavy ? 0.15f : 0.10f);
            RunnerScreenFlash.Flash(heavy ? Gold : Cyan, heavy ? 0.16f : 0.10f, heavy ? 0.22f : 0.12f);
            Shake(heavy ? 0.20f : 0.09f, heavy ? 0.24f : 0.12f);
            Punch(heavy ? 0.08f : 0.04f);
        }

        public static void BossDefeated(Vector3 position)
        {
            RunnerAudio.Clear();
            RunnerEffects.Burst(position, Gold, 44, 9f, 0.17f);
            RunnerScreenFlash.Flash(Gold, 0.45f, 0.38f);
            Shake(0.35f, 0.38f);
            Punch(0.12f);
        }

        public static void Fail()
        {
            RunnerAudio.Fail();
            RunnerScreenFlash.Flash(Red, 0.38f, 0.34f);
            Shake(0.28f, 0.32f);
        }

        public static void Warning()
        {
            RunnerAudio.Warning();
        }

        public static void Sweep()
        {
            RunnerAudio.Sweep();
            Shake(0.12f, 0.14f);
        }

        public static void Flight()
        {
            RunnerAudio.Flight();
            RunnerScreenFlash.Flash(Cyan, 0.28f, 0.16f);
            Shake(0.10f, 0.16f);
        }

        private static void Shake(float strength, float duration)
        {
            var camera = RunnerCamera.Instance;
            if (camera != null)
                camera.Shake(strength, duration);
        }

        private static void Punch(float amount)
        {
            var camera = RunnerCamera.Instance;
            if (camera != null)
                camera.Punch(amount);
        }
    }
}
