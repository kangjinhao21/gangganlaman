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
    private void OnWorkButtonClicked()
    {
        if (!isActiveAndEnabled || !panel || panel.IsWorking || ownsDesktopLock ||
            (desktopGroup && (!desktopGroup.interactable || !desktopGroup.blocksRaycasts))) return;
        if (!WorkController.Instance || !WorkController.Instance.Work()) return;
        // 经济结算仍采用 B 的即时结算；面板只负责演出。
        if (desktopGroup)
        {
            previousInteractable = desktopGroup.interactable;
            previousRaycasts = desktopGroup.blocksRaycasts;
            ownsDesktopLock = true;
            desktopGroup.interactable = false;
            desktopGroup.blocksRaycasts = false;
        }
        workPanel.SetActive(true);
        panel.Work();
    }
}
