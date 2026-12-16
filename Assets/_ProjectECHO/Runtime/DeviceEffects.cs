using UnityEngine;

namespace ProjectEcho
{
    public sealed class DeviceEffects : MonoBehaviour
    {
        public AnimatedModel emp, stun, smoke, decoy;
        public GameObject decoyDisc;

        // Tâm đĩa trong các bản xuất FBX nằm cách gốc khoảng 30 m.
        public static void CenterDisc(Transform disc, Renderer body)
        {
            disc.position += disc.parent.position - body.bounds.center;
        }

        public void Play(SupportDevice device, PlayerTuning tuning)
        {
            var model = device.Item switch
            {
                SupportItem.Emp => emp,
                SupportItem.Stun => stun,
                SupportItem.Smoke => smoke,
                _ => decoy
            };
            var effect = new GameObject(device.Item + " effect").transform;
            bool attached = device.Item is SupportItem.Decoy or SupportItem.Smoke;
            effect.SetParent(attached ? device.transform : transform, false);
            effect.position = device.transform.position;
            float scale = device.Item switch
            {
                SupportItem.Emp => tuning.empRadius / 4.85f,
                SupportItem.Stun => tuning.stunRadius / 4.55f,
                SupportItem.Smoke => tuning.smokeRadius / 3f,
                _ => 1
            };
            var parentScale = effect.parent.lossyScale;
            effect.localScale = new Vector3(scale / parentScale.x, scale / parentScale.y, scale / parentScale.z);
            var rig = model.Create(effect);
            if (device.Item == SupportItem.Decoy)
                CenterDisc(rig.transform, rig.transform.Find("Hologram").GetComponent<Renderer>());
            if (device.Item == SupportItem.Emp) effect.position -= Vector3.up * 0.08f;
            float duration = device.Item == SupportItem.Smoke ? tuning.smokeSeconds : model.clip.length;
            effect.gameObject.AddComponent<DeviceAnimation>().Play(rig, model, duration, device.Item == SupportItem.Decoy);
        }
    }
}
