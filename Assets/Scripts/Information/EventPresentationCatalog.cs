using System;
using UnityEngine;

// 展示的补充配置。独立保存，原 XLSX 导入器不会覆盖它。
[CreateAssetMenu(menuName = "Kurumi/Event Presentation Catalog")]
public sealed class EventPresentationCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string eventId;
        public int nodeId;
        // 玩家可见的公开标题。
        public string publicTitle;
        [TextArea(2, 4)] public string shortSummary;
        [TextArea(4, 20)] public string detailBody;
        public Sprite image;
        [Min(0)] public int mailDelaySlots;
        public bool keepWaitingAcrossDays;
    }
    public Entry[] entries = Array.Empty<Entry>();
    public Entry Find(string eventId, int nodeId)
    {
        if (entries == null) return null;
        return Array.Find(entries, e => e != null &&
            e.eventId == eventId && e.nodeId == nodeId);
    }
}
