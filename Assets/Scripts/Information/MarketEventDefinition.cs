using System;
using UnityEngine;

// 在 Project 的创建菜单中添加市场事件资源。
[CreateAssetMenu(menuName = "Kurumi/Market Event")]
public class MarketEventDefinition : ScriptableObject
{
    // 每份资源描述一个事件，含真假、能否跨日及全部节点。
    public string eventId;
    public bool isTrueEvent = true;
    public bool crossesDays;
    // 只在 ALL IN 模式的事件池里参与抽选
    public bool allModeOnly;
    // 只在夜间（剩余时间 <= 一半）参与抽选
    public bool nightOnly;
    public Node[] nodes;

    // 一个节点对应事件的一个阶段。
    [Serializable]
    public class Node
    {
        public int id = 1;
        public int parentId; // 0 表示根节点
        // 节点持续时间按消耗的行动格数计算。
        [Min(1)] public int duration = 1;
        // ALL IN 模式下这个节点会顺带施加的一次性效果（普通模式忽略）
        public Kurumi.Core.AllEffect allEffect = Kurumi.Core.AllEffect.None;
        public float allParam;
        // 三个数依次修正上涨概率、上涨幅度和下跌幅度。
        public float upChancePoints;
        public float upMagnitudePoints;
        public float downMagnitudePoints;
        // 标题进入简报，四份正文分别发到对应渠道。
        public string headline;
        // 保存飞书事件表 H 列，供右栏简报显示。
        [TextArea(2, 8)] public string bulletinBody;
        [TextArea] public string news;
        [TextArea] public string chat;
        [TextArea] public string mail;
        [TextArea] public string dm;
    }
}