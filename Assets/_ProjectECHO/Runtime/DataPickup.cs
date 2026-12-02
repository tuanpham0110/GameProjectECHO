using UnityEngine;

namespace ProjectEcho
{
    public enum MissionDataType { ResearchFile, MemoryFragment, CloneId, DnaSample, AccessKey }

    public sealed class DataPickup : Interactable
    {
        public string dataId;
        public string displayName = "Gói dữ liệu";
        public MissionDataType category;
        public string loreTitle;
        [TextArea(2, 5)] public string logSnippet;
        public string EvidenceTitle => !string.IsNullOrWhiteSpace(loreTitle) ? loreTitle :
            !string.IsNullOrWhiteSpace(displayName) ? displayName : CategoryName(category);
        private Renderer[] renderers;
        private MaterialPropertyBlock highlight;
        private bool scanned;
        public override string Prompt => EvidenceTitle;
        public override void Interact(PlayerController player) => player.Level.game.Collect(dataId, EvidenceTitle, category, logSnippet);

        public static string CategoryName(MissionDataType type) => type switch
        {
            MissionDataType.MemoryFragment => "Memory Fragment",
            MissionDataType.CloneId => "Clone ID",
            MissionDataType.DnaSample => "DNA Sample",
            MissionDataType.AccessKey => "Access Key",
            _ => "Research File"
        };
        public void SetCollected(bool value)
        {
            if (value) SetScanned(false);
            gameObject.SetActive(!value);
        }

        public void SetScanned(bool value)
        {
            if (value == scanned) return;
            scanned = value;
            renderers ??= GetComponentsInChildren<Renderer>(true);
            highlight ??= new MaterialPropertyBlock();
            highlight.SetColor("_EmissionColor", new Color(0.02f, 1.8f, 1.56f));
            foreach (var renderer in renderers) renderer.SetPropertyBlock(value ? highlight : null);
        }
    }
}
