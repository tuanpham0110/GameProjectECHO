using UnityEngine;

namespace ProjectEcho
{
    public sealed class DeviceAnimation : MonoBehaviour
    {
        private GameObject rig;
        private AnimatedModel model;
        private float elapsed, duration;
        private bool loop;
        private Transform[] smokeParts;
        private Transform[] empRings;
        private float ringScale;
        private Vector3[] unscaled;

        public void Play(GameObject instance, AnimatedModel source, float seconds, SupportItem item, float fieldScale)
        {
            rig = instance;
            model = source;
            duration = Mathf.Max(0.01f, seconds);
            loop = item == SupportItem.Decoy;
            if (item == SupportItem.Emp)
            {
                var root = rig.transform;
                empRings = new[] { root.Find("EMP_Field"), root.Find("EMP_Tracker"), root.Find("Shockwaves") };
                ringScale = fieldScale;
                ScaleEmpRings();
            }
            if (item == SupportItem.Smoke)
            {
                var parts = rig.GetComponentsInChildren<Renderer>();
                smokeParts = System.Array.ConvertAll(parts, part => part.transform);
            }
        }

        // FBX ghi lại localScale ở mỗi mẫu. Chỉ mở rộng các vòng, giữ tia điện và thân bẫy cùng tỉ lệ.
        private void ScaleEmpRings()
        {
            foreach (var ring in empRings) ring.localScale *= ringScale;
        }

        private void Update()
        {
            if (GameClock.Delta <= 0) return;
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
            if (smokeParts == null)
            {
                model.Sample(rig, elapsed / duration);
                if (empRings != null) ScaleEmpRings();
                return;
            }
            // Giữ nhịp bung và chuyển động của FBX. Làm tan từng cụm tại chỗ trước khi hết thời gian che mắt.
            // Một số node có thể không có đường cong scale. Khôi phục trước khi lấy mẫu để không nhân dồn theo FPS.
            if (unscaled != null)
                for (int i = 0; i < smokeParts.Length; i++) smokeParts[i].localScale = unscaled[i];
            model.Sample(rig, elapsed / model.clip.length);
            float fade = Mathf.Min(0.85f, duration * 0.3f);
            float remaining = duration - elapsed;
            if (remaining >= fade) return;
            float size = Mathf.SmoothStep(0, 1, remaining / fade);
            unscaled ??= new Vector3[smokeParts.Length];
            for (int i = 0; i < smokeParts.Length; i++)
            {
                unscaled[i] = smokeParts[i].localScale;
                smokeParts[i].localScale = unscaled[i] * size;
            }
        }
    }
}
