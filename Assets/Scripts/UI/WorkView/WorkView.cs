using UnityEngine;
using UnityEngine.UI;

public class WorkView : MonoBehaviour
{
    public Button workButton;
    public GameObject workPanel;
    [SerializeField] private CanvasGroup desktopGroup;
    private WorkPanel panel;
    private bool ownsDesktopLock;
    private bool previousInteractable, previousRaycasts;

    private void Awake()
    {
        panel = workPanel ? workPanel.GetComponent<WorkPanel>() : null;
        if (!workButton || !panel)
        {
            Debug.LogError("WorkView: missing references.", this);
            enabled = false;
        }
    }
    private void OnEnable()
    {
        if (!workButton || !panel) return;
        workButton.onClick.AddListener(OnWorkButtonClicked);
        panel.Closed += ReleaseDesktop;
    }
    private void OnDisable()
    {
        if (workButton) workButton.onClick.RemoveListener(OnWorkButtonClicked);
        if (panel) panel.Closed -= ReleaseDesktop;
        if (ownsDesktopLock && workPanel) workPanel.SetActive(false);
        ReleaseDesktop();
    }
    private void ReleaseDesktop()
    {
        if (!ownsDesktopLock) return;
        ownsDesktopLock = false;
        if (desktopGroup)
        {
            desktopGroup.interactable = previousInteractable;
            desktopGroup.blocksRaycasts = previousRaycasts;
        }
    }
    /// <summary>演出播完才真正扣时间、发工资，顺序与策划案一致。</summary>
    private void OnWorkFinished()
    {
        if (WorkController.Instance) WorkController.Instance.Work();
        ReleaseDesktop();
    }
    private void OnWorkButtonClicked()
    {
        if (!isActiveAndEnabled || !panel || panel.IsWorking || ownsDesktopLock ||
            (desktopGroup && (!desktopGroup.interactable || !desktopGroup.blocksRaycasts))) return;
        // 商店 / 背包 / A 的窗口开着时不允许再开打工
        if (!BPanelGuard.CanOpenPanel(out string reason))
        {
            Debug.Log("[WorkView] 打不开打工：" + reason);
            return;
        }
        // 先只做资格检查（不扣时不发钱），演出结束再真正结算。
        if (!WorkController.Instance || !WorkController.Instance.CanWork()) return;
        // 只播演出，钱和时间在 OnWorkFinished 里结算。
        if (desktopGroup)
        {
            previousInteractable = desktopGroup.interactable;
            previousRaycasts = desktopGroup.blocksRaycasts;
            ownsDesktopLock = true;
            desktopGroup.interactable = false;
            desktopGroup.blocksRaycasts = false;
        }
        workPanel.SetActive(true);
        panel.Play(OnWorkFinished);
    }
}
