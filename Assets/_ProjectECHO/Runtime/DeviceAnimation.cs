using UnityEngine;

namespace ProjectEcho
{
    public sealed class DeviceAnimation : MonoBehaviour
    {
        private GameObject rig;
        private AnimatedModel model;
        private float elapsed, duration;
        private bool loop;

        public void Play(GameObject instance, AnimatedModel source, float seconds, bool repeat)
        {
            rig = instance;
            model = source;
            duration = Mathf.Max(0.01f, seconds);
            loop = repeat;
        }

        private void Update()
        {
            elapsed += GameClock.Delta;
            if (elapsed >= duration)
            {
                if (!loop)
                {
                    Destroy(gameObject);
                    return;
                }
                elapsed %= duration;
            }
            model.Sample(rig, elapsed / duration);
        }
    }
}
