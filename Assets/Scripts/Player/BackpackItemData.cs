using System;

/// <summary>
/// 背包里的一件物品（纯数据，不挂 GameObject）。
/// 和 BackpackItems（UI 视图）分开：数据用 new 创建，视图用 Instantiate 预制体创建。
/// </summary>
[Serializable]
public class BackpackItemData
{
    public ItemData itemData;
    public int count;

    public BackpackItemData() { }

    public BackpackItemData(ItemData data, int count = 1)
    {
        this.itemData = data;
        this.count = count;
    }
}
