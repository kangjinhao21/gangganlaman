using System;
using UnityEngine;
public enum ItemType 
{
    Time,
    Information,
    Risk,
    Speculation

}


// 这个特性会在 Unity 编辑器的 Assets -> Create 菜单中生成一个快捷入口
[CreateAssetMenu(fileName = "NewItemData", order = 1)]
public class ItemData : ScriptableObject
{
    [Header("基础信息")]
    public string itemName;
    public ItemType ItemType;
    public Sprite icon;
    public bool timely;
    public bool canUse;
    public int size;
    public float price;
    [TextArea(10, 50)]
    public string text;

    //  [Header("属性")]

    public ItemData Clone()
    {
        // MemberwiseClone 是 C# 自带的浅拷贝魔法方法
        return Instantiate(this);
    }
}
