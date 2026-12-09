using System;
using UnityEngine;

// �� Project �Ĵ����˵��������г��¼���Դ��
[CreateAssetMenu(menuName = "Kurumi/Market Event")]
public class MarketEventDefinition : ScriptableObject
{
    // ÿ����Դ����һ���¼�������١��ܷ���ռ�ȫ���ڵ㡣
    public string eventId;
    public string eventName;
    public bool isTrueEvent = true;
    public bool crossesDays;
    // ֻ�� ALL IN ģʽ���¼���������ѡ
    public bool allModeOnly;
    // ֻ��ҹ�䣨ʣ��ʱ�� <= һ�룩�����ѡ
    public bool nightOnly;
    public Node[] nodes;

    // һ���ڵ��Ӧ�¼���һ���׶Ρ�
    [Serializable]
    public class Node
    {
        public int id = 1;
        public int parentId; // 0 ��ʾ���ڵ�
        // �ڵ����ʱ�䰴���ĵ��ж��������㡣
        [Min(1)] public int duration = 1;
        // ALL IN ģʽ������ڵ��˳��ʩ�ӵ�һ����Ч������ͨģʽ���ԣ�
        public Kurumi.Core.AllEffect allEffect = Kurumi.Core.AllEffect.None;
        public float allParam;
        // �����������������Ǹ��ʡ����Ƿ��Ⱥ��µ����ȡ�
        public float upChancePoints;
        public float upMagnitudePoints;
        public float downMagnitudePoints;
        // �������򱨣��ķ����ķֱ𷢵���Ӧ������
        public string headline;
        // 事件配图（ALL 模式事件用）。
        public Sprite image;
        // ��������¼��� H �У�����������ʾ��
        [TextArea(2, 8)] public string bulletinBody;
        [TextArea] public string news;
        [TextArea] public string chat;
        [TextArea] public string mail;
        [TextArea] public string dm;
    }
}