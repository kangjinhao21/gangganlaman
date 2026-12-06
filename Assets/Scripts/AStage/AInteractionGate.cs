using System.Collections.Generic;
using UnityEngine;

// A 的窗口共用一把桌面锁。B 窗口只登记根对象，不改其业务代码。
public sealed class AInteractionGate : MonoBehaviour
{
    [SerializeField] private CanvasGroup desktopGroup;
    [SerializeField] private GameObject[] otherPanels;
    private readonly HashSet<object> owners = new HashSet<object>();
    private bool oldInteractable, oldRaycasts, pendingRestore, lastCanAct;
    public event System.Action StateChanged;
    public bool IsRestoring { get; private set; }
    public bool IsGameOver { get; private set; }
    public bool OtherPanelOpen
    {
        get
        {
            if (otherPanels == null) return false;
            foreach (var panel in otherPanels)
                if (panel && panel.activeInHierarchy) return true;
            return false;
        }
    }
    public bool AnyWindowOpen => owners.Count > 0 || OtherPanelOpen;
    public bool CanAct => isActiveAndEnabled && !IsRestoring &&
        !IsGameOver && !GameResultPanel.AnyShown && Time.timeScale > 0;
    public bool CanEnter => CanAct && !AnyWindowOpen && desktopGroup &&
        desktopGroup.interactable && desktopGroup.blocksRaycasts;

    public bool TryOpen(object owner)
    {
        if (owner == null || !CanEnter) return false;
        oldInteractable = desktopGroup.interactable;
        oldRaycasts = desktopGroup.blocksRaycasts;
        owners.Add(owner);
        pendingRestore = false;
        desktopGroup.interactable = false;
        desktopGroup.blocksRaycasts = false;
        return true;
    }
    public void Close(object owner)
    {
        if (!owners.Remove(owner)) return;
        pendingRestore = owners.Count == 0;
        TryRestoreDesktop();
    }
    private void LateUpdate()
    {
        TryRestoreDesktop();
        if (lastCanAct == CanAct) return;
        lastCanAct = CanAct;
        StateChanged?.Invoke();
    }
    private void TryRestoreDesktop()
    {
        if (!pendingRestore || OtherPanelOpen || IsRestoring ||
            IsGameOver || GameResultPanel.AnyShown || !desktopGroup) return;
        desktopGroup.interactable = oldInteractable;
        desktopGroup.blocksRaycasts = oldRaycasts;
        pendingRestore = false;
    }
    // B 进入终局时调用。不能只用结局图片是否显示来判定业务状态。
    public void SetGameOver(bool value) { IsGameOver = value; StateChanged?.Invoke(); }
    public void SetRestoring(bool value) { IsRestoring = value; StateChanged?.Invoke(); }
}
