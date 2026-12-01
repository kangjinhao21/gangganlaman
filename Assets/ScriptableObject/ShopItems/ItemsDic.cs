using UnityEngine;
using System.Collections.Generic;

public class ItemsDic : MonoBehaviour
{
    // 单例实例：让你可以在任何地方直接用 ItemsDic.Instance 来调用
    public static ItemsDic Instance { get; private set; }

    [Header("把所有物品拖到这里")]
    public List<ItemData> itemsList = new List<ItemData>(); // 去掉 static，就能显示了！

    private void Awake()
    {
        // 初始化单例
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // 提供一个通过名字获取的方法（改了个更规范的名字）
    public ItemData GetItemByName(string itemName)
    {
        ItemData item = itemsList.Find(x => x.itemName == itemName);
        if (item == null)
        {
            Debug.LogError($"【ItemsDic】找不到名字为 {itemName} 的物品，请检查是否拖入列表中！");
        }
        return item;
    }

    // 如果你确实想用索引（比如 0, 1, 2）来获取
    public ItemData GetItemByIndex(int index)
    {
        if (index >= 0 && index < itemsList.Count)
        {
            return itemsList[index];
        }
        Debug.LogError($"【ItemsDic】索引 {index} 越界！");
        return null;
    }
}