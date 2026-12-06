using TMPro;
using UnityEngine.EventSystems;
using UnityEngine;

// 单篇文章模板：每个副本拥有自己的 UI 引用。
public class InformationArticleView : MonoBehaviour, IPointerClickHandler
{
    public event System.Action Selected;
    // 标题、正文或背景被点击时，选中这条消息。
    public void OnPointerClick(PointerEventData eventData)
    {
        if (!eventData.dragging) Selected?.Invoke();
    }

    // 从同一个文章模板拖入标题和正文。
    public TMP_Text titleText;
    public TMP_Text bodyText;
    // 确认引用都属于本模板，避免修改另一篇文章的内容。
    public bool IsConfigured()
    {
        return titleText && bodyText &&
            titleText.transform.IsChildOf(transform) &&
            bodyText.transform.IsChildOf(transform);
    }
}