using UnityEngine;

namespace ProjectEcho
{
    // Dùng cùng đồng hồ gameplay cho các FBX đồng bộ, kể cả khi tạm dừng hoặc chạy lại.
    [System.Serializable]
    public struct AnimatedModel
    {
        public GameObject model;
        public AnimationClip clip;

        public GameObject Create(Transform parent)
        {
            var rig = Object.Instantiate(model, parent, false);
            // Player yêu cầu Animator trên chính gốc dùng SampleAnimation, kể cả FBX chỉ có blend shape.
            if (!rig.TryGetComponent<Animator>(out var animator)) animator = rig.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            foreach (var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                skin.updateWhenOffscreen = true;
            Sample(rig, 0);
            return rig;
        }

        public void Sample(GameObject rig, float progress) =>
            clip.SampleAnimation(rig, Mathf.Clamp01(progress) * clip.length);
    }
}
