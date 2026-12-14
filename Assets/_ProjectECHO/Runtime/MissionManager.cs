using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectEcho
{
    public enum RelayState { Idle, Transmitting, Complete }

    /// <summary>Discovered lore survives capture; HasData determines whether its mission item is still held.</summary>
    public sealed class EvidenceEntry
    {
        public string Id { get; }
        public MissionDataType Category { get; }
        public string Title { get; }
        public string Snippet { get; }

        public EvidenceEntry(string id, MissionDataType category, string title, string snippet)
        {
            Id = id;
            Category = category;
            Title = string.IsNullOrWhiteSpace(title) ? DataPickup.CategoryName(category) : title;
            Snippet = snippet ?? "";
        }
    }

    public sealed class MissionManager
    {
        private readonly LevelRules rules;
        private readonly List<string> data = new();
        private readonly List<EvidenceEntry> evidence = new();
        public IReadOnlyList<EvidenceEntry> Evidence { get; }
        private int highestThreat = 1;

        public int ValidData => data.Count;
        public int RequiredData => rules.requiredData;
        public int Threat { get; private set; } = 1;
        public RelayState Relay { get; private set; }
        public float RelayProgress { get; private set; }
        public bool CanExit => Relay == RelayState.Complete && ValidData >= RequiredData;

        public MissionManager(LevelRules rules)
        {
            this.rules = rules;
            Evidence = evidence.AsReadOnly();
        }

        public bool Collect(string id, MissionDataType category = MissionDataType.ResearchFile, string title = null, string snippet = null)
        {
            if (string.IsNullOrWhiteSpace(id) || data.Contains(id)) return false;
            data.Add(id);
            if (!evidence.Exists(entry => entry.Id == id)) evidence.Add(new EvidenceEntry(id, category, title, snippet));
            RefreshThreat();
            return true;
        }

        public bool HasData(string id) => data.Contains(id);

        public bool BeginRelay()
        {
            if (Relay != RelayState.Idle || ValidData < RequiredData) return false;
            Relay = RelayState.Transmitting;
            RefreshThreat();
            return true;
        }

        public bool TickRelay(float seconds, bool inside)
        {
            if (Relay != RelayState.Transmitting || !inside || seconds <= 0) return false;
            RelayProgress = Mathf.Min(1, RelayProgress + seconds / rules.relaySeconds);
            if (RelayProgress < 0.999999f) return false;
            RelayProgress = 1;
            Relay = RelayState.Complete;
            return true;
        }

        public IReadOnlyList<string> ApplyCapture(bool protectedByArmor, Func<int, int> selectIndex)
        {
            // GDD 6.3.3, tr. 81. Giáp giữ các gói dữ liệu. Bị bắt giữa lúc truyền vẫn hủy lượt truyền.
            bool protectDelivery = Relay == RelayState.Complete && (!rules.invalidateCompletedRelay || protectedByArmor);
            var lost = new List<string>();
            if (!protectedByArmor && !protectDelivery)
            {
                int count = Mathf.Min(rules.captureLoss, data.Count);
                for (int i = 0; i < count; i++)
                {
                    int index = selectIndex(data.Count);
                    lost.Add(data[index]);
                    data.RemoveAt(index);
                }
            }
            if (!protectDelivery)
            {
                Relay = RelayState.Idle;
                RelayProgress = 0;
            }
            RefreshThreat();
            return lost;
        }

        private void RefreshThreat()
        {
            int current = Relay == RelayState.Idle ? rules.GetThreat(data.Count) : 4;
            highestThreat = Mathf.Max(highestThreat, current);
            Threat = rules.escalation == EscalationPolicy.HighestReached ? highestThreat : current;
        }
    }
}
