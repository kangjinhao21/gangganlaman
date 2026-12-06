using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 每一页的配置与本次运行中的独立状态。
[Serializable]
public class InformationPage
{
    // 从这个游戏日开始，文章才会出现在窗口里。
    [Min(1)] public int firstDay = 1;
    public string pageKey;
    [NonSerialized] public bool hasJudgment, judgedTrue;
    public string eventId;  // 可选来源编号；不通过阅读触发市场效果

    // 消息是否拥有可鉴别的事件来源。
    [NonSerialized] public bool hasTruthSource;

    // 来源事件的实际真假。
    [NonSerialized] public bool sourceIsTrue;

    [NonSerialized] public bool isRead;
    public string title;
    [TextArea(3, 12)] public string body;
    // 新开一局时清除文章的阅读记录。
    public void ResetRuntime()
    {
        isRead = false;
    }
}

// 每个 Overlay 保存自己的入口、滚动区和模板。
public class InformationReaderView : MonoBehaviour
{
    public string channelTitle;
    public Button entryButton;
    public ScrollRect scrollRect;
    public InformationArticleView articleTemplate;
    public Button returnButton;
    public InformationPage[] pages = Array.Empty<InformationPage>();
    public TMP_Text statusText;
    public TMP_Dropdown pendingMailDropdown;

    // 打开渠道前，检查窗口引用和文章配置是否齐全。
    public bool IsConfigured()
    {
        if (!entryButton || !scrollRect || !scrollRect.content ||
            !scrollRect.viewport || !scrollRect.verticalScrollbar ||
            !articleTemplate || !returnButton || pages == null ||
            articleTemplate.transform.parent != scrollRect.content ||
            !articleTemplate.IsConfigured()) return false;
        foreach (InformationPage item in pages)
            if (item == null) return false;
        return true;
    }
}