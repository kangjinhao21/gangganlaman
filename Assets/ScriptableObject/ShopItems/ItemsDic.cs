using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 全局道具表。除了在 Inspector 里手动拖，也会自动从 Assets/Resources/ShopItems 加载，
/// 这样新建的道具资产不用一个个拖进列表。
/// </summary>
public class ItemsDic : MonoBehaviour
{
    public static ItemsDic Instance { get; private set; }

    [Header("把物品拖到这里（留空则自动从 Resources/ShopItems 加载）")]
    public List<ItemData> itemsList = new List<ItemData>();

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        AutoLoadFromResources();
    }

    /// <summary>把 Resources/ShopItems 下没手动拖进来的道具补进列表。</summary>
    private void AutoLoadFromResources()
    {
        var loaded = Resources.LoadAll<ItemData>("ShopItems");
        if (loaded == null || loaded.Length == 0) return;

        for (int i = 0; i < loaded.Length; i++)
        {
            var data = loaded[i];
            if (data == null) continue;
            if (itemsList.Contains(data)) continue;
            if (itemsList.Exists(x => x != null && x.itemName == data.itemName)) continue;
            itemsList.Add(data);
        }
    }

    public ItemData GetItemByName(string itemName)
    {
        var item = itemsList.Find(x => x != null && x.itemName == itemName);
        if (item == null)
            Debug.LogError($"[ItemsDic] 找不到名字为 {itemName} 的物品，请检查是否拖入列表。");
        return item;
    }

    public ItemData GetItemByIndex(int index)
    {
        if (index >= 0 && index < itemsList.Count) return itemsList[index];
        Debug.LogError($"[ItemsDic] 索引 {index} 越界。");
        return null;
    }
}
