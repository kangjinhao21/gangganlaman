using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 事件详情窗口只读数据，不扣时、不抽分支、不发股票涨跌事件。
public sealed class EventDetailWindow : MonoBehaviour
{
    [SerializeField] private MarketEventController market;
    [SerializeField] private AInteractionGate gate;
    [SerializeField] private GameObject overlay;
    [SerializeField] private Button openButton, previousButton, nextButton, closeButton;
    [SerializeField] private TMP_Text titleText, bodyText, pageText;
    [SerializeField] private Image eventImage;
    [SerializeField] private LayoutElement imageLayout;
    [SerializeField] private ScrollRect scroll;
    private bool ready;
    public bool IsOpen => overlay && overlay.activeSelf;
    private void Awake()
    {
        ready = market && gate && overlay && openButton && previousButton &&
            nextButton && closeButton && titleText && bodyText && pageText &&
            eventImage && imageLayout && scroll && scroll.content && scroll.viewport;
        if (!ready)
        {
            Debug.LogError("事件详情引用未绑定完整。", this);
            enabled = false; return;
        }
        overlay.SetActive(false);
    }
    private void OnEnable()
    {
        if (!ready) return;
        openButton.onClick.AddListener(Open);
        previousButton.onClick.AddListener(Previous);
        nextButton.onClick.AddListener(Next);
        closeButton.onClick.AddListener(Close);
        market.DisplayChanged += Refresh;
    }
    private void OnDisable()
    {
        if (!ready) return;
        openButton.onClick.RemoveListener(Open);
        previousButton.onClick.RemoveListener(Previous);
        nextButton.onClick.RemoveListener(Next);
        closeButton.onClick.RemoveListener(Close);
        market.DisplayChanged -= Refresh;
        Close();
    }
    private void Update()
    {
        if (IsOpen && (gate.IsGameOver || GameResultPanel.AnyShown)) Close();
    }
    public void Open()
    {
        if (!ready || IsOpen || market.EventCount == 0 || !gate.TryOpen(this)) return;
        overlay.SetActive(true);
        Refresh();
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
    }
    public void Close()
    {
        if (!overlay || !IsOpen) return;
        overlay.SetActive(false);
        gate.Close(this);
    }
    private void Previous() { if (IsOpen && gate.CanAct) market.MoveSelected(-1); }
    private void Next() { if (IsOpen && gate.CanAct) market.MoveSelected(1); }
    private void Refresh()
    {
        if (!IsOpen) return;
        if (!market.TryGetDetail(out string title, out string body, out Sprite picture))
        { Close(); return; }
        titleText.text = title;
        bodyText.text = body ?? "";
        eventImage.gameObject.SetActive(picture != null);
        eventImage.sprite = picture;
        eventImage.preserveAspect = true;
        if (picture)
        {
            float width = Mathf.Max(1, scroll.viewport.rect.width - 40);
            imageLayout.preferredHeight = Mathf.Min(360,
                width * picture.rect.height / Mathf.Max(1, picture.rect.width));
        }
        pageText.text = $"{market.SelectedIndex + 1}/{market.EventCount}";
        previousButton.interactable = nextButton.interactable = market.EventCount > 1;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1;
    }
}
