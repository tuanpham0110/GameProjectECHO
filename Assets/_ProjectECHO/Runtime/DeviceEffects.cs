using UnityEngine;

namespace ProjectEcho
{
    public sealed class DeviceEffects : MonoBehaviour
    {
        public AnimatedModel emp, stun, smoke, decoy;
        public GameObject decoyDisc;
        public Transform grenadeModel;

        // Cùng tỉ lệ và điểm đặt cho thân Bay ở trạng thái chờ và toàn bộ FBX khi kích hoạt.
        internal const float EmpGroundOffset = 0.08f;
        private static float EmpScale(PlayerTuning tuning) => tuning.empRadius / 4.85f;

        // Nửa kích thước Bay theo trục thế giới sau phép đổi trục của FBX, chưa nhân tỉ lệ trường.
        internal static Vector3 EmpHalfSize(PlayerTuning tuning) =>
            new Vector3(2.17f, 1.59f, 2.28f) * EmpScale(tuning);

        // Tâm đĩa trong các bản xuất FBX nằm cách gốc khoảng 30 m.
        public static void CenterDisc(Transform disc, Renderer body)
        {
            disc.position += disc.parent.position - body.bounds.center;
        }

        internal GameObject CreateVisual(SupportItem item, Transform parent, PlayerTuning tuning)
        {
            if (item == SupportItem.Emp)
            {
                var trap = new GameObject("Device").transform;
                trap.SetParent(parent, false);
                trap.localPosition = Vector3.down * EmpGroundOffset;
                // Bay kế thừa góc xoay đổi trục từ gốc FBX.
                trap.localRotation = emp.model.transform.localRotation;
                trap.localScale = emp.model.transform.localScale * EmpScale(tuning);
                Instantiate(emp.model.transform.Find("Bay"), trap, false).name = "Bay";
                return trap.gameObject;
            }

            if (item == SupportItem.Decoy)
            {
                var disc = Instantiate(decoyDisc, parent, false);
                disc.transform.localScale = Vector3.one * 0.44f;
                CenterDisc(disc.transform, disc.GetComponent<Renderer>());
                return disc;
            }

            // Chỉ lấy thân thiết bị. Đế và cột chiếu dành riêng cho vật phẩm chưa nhặt.
            var visual = new GameObject("Device");
            visual.transform.SetParent(parent, false);
            foreach (Transform part in grenadeModel)
            {
                if (part.name is "Pad" or "Accent pad" or "Accent projection") continue;
                var mesh = Instantiate(part, visual.transform, false);
                mesh.name = part.name;
                if (part.name == "Accent cell")
                    SupportDevice.Tint(mesh.GetComponent<Renderer>(), SupportDevice.ItemColor(item), true);
            }
            return visual;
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
                SupportItem.Emp => EmpScale(tuning),
                SupportItem.Stun => tuning.stunRadius / 4.55f,
                SupportItem.Smoke => tuning.smokeRadius / 3f,
                _ => 1
            };
            var parentScale = effect.parent.lossyScale;
            effect.localScale = new Vector3(scale / parentScale.x, scale / parentScale.y, scale / parentScale.z);
            var rig = model.Create(effect);
            if (device.Item == SupportItem.Decoy)
                CenterDisc(rig.transform, rig.transform.Find("Hologram").GetComponent<Renderer>());
            if (device.Item == SupportItem.Emp) effect.position -= Vector3.up * EmpGroundOffset;
            float duration = device.Item == SupportItem.Smoke ? tuning.smokeSeconds : model.clip.length;
            effect.gameObject.AddComponent<DeviceAnimation>().Play(rig, model, duration, device.Item == SupportItem.Decoy);
        }
    }
}
