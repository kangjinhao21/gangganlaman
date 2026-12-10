using System;

/// <summary>背包物品纯数据，与 UI 格子分离。</summary>
[Serializable]
public class BackpackItemData
{
    public ItemData itemData;
    public int count;

    // 免费购买、不可出售的数量。
    public int freeCount;

    public BackpackItemData() { }

    public BackpackItemData(ItemData data, int count = 1, int freeCount = 0)
    {
        this.itemData = data;
        this.count = count;
        this.freeCount = freeCount;
    }
}
