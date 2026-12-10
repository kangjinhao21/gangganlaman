using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Kurumi.Save;

public class PauseMenu : MonoBehaviour
{
    [Header("面板")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text hintText;
    [SerializeField] private TMP_Text slotHintText;

    [Header("主菜单按钮")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button saveButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;

    [Header("存档 / 读档共用槽位")]
    [SerializeField] private GameObject slotPanel;
    [SerializeField] private Button[] slotButtons = new Button[SaveSystem.SlotCount];
    [SerializeField] private TMP_Text[] slotLabels = new TMP_Text[SaveSystem.SlotCount];
    [SerializeField] private Button closeSlotButton;

    [Header("配置")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private bool isOpen;
    private enum SlotMode { None, Save, Load }
    private SlotMode slotMode;
    private int pendingOverwrite;
    private float overwriteReadyAt;
    private bool isSaving;

    public bool IsOpen => isOpen;

    // 保留腱鞘炎修复：暂停与槽位按钮不受三连点限制。
    public bool IsTendinitisExempt(Button button)
    {
        if (button == null) return false;
        Transform t = button.transform;
        return (panel != null && t.IsChildOf(panel.transform)) ||
               (slotPanel != null && t.IsChildOf(slotPanel.transform));
    }

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (slotPanel != null) slotPanel.SetActive(false);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (saveButton != null) saveButton.onClick.AddListener(SaveGame);
        if (loadButton != null) loadButton.onClick.AddListener(OpenSlots);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(BackToMainMenu);
        if (quitButton != null) quitButton.onClick.AddListener(QuitGame);
        if (closeSlotButton != null) closeSlotButton.onClick.AddListener(CloseSlots);
        for (int i = 0; slotButtons != null && i < slotButtons.Length && i < SaveSystem.SlotCount; i++)
        {
            int slot = i + 1;
            if (slotButtons[i] != null) slotButtons[i].onClick.AddListener(() => OnSlotClicked(slot));
        }
    }

    private void Update()
    {
        if (GameResultPanel.AnyShown || GameSession.IsOver) return;
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Toggle();
#else
        if (Input.GetKeyDown(KeyCode.Escape)) Toggle();
#endif
    }

    public void Toggle()
    {
        if (!isOpen && (GameResultPanel.AnyShown || GameSession.IsOver)) return;
        // 保留第一轮修复：ESC 优先取消印记选牌，不扣除道具。
        var board = FindAnyObjectByType<CardBoardController>();
        if (board != null && board.SelectionMode)
        {
            board.ExitSelectionMode();
            SettlementToast.Notify("已取消印记选择，道具未消耗", true);
            return;
        }
        if (isOpen && slotPanel != null && slotPanel.activeSelf) CloseSlots();
        else if (isOpen) Resume();
        else Open();
    }

    public void Open()
    {
        if (GameResultPanel.AnyShown || GameSession.IsOver || panel == null) return;
        slotMode = SlotMode.None;
        pendingOverwrite = 0;
        isOpen = true;
        if (panel != null) panel.SetActive(true);
        if (slotPanel != null) slotPanel.SetActive(false);
        Time.timeScale = 0f;
        SetHint("按 ESC 继续游戏");
    }

    public void Resume()
    {
        var gate = FindAnyObjectByType<AInteractionGate>();
        if (gate != null && gate.IsRestoring)
        {
            SetHint("游戏状态异常，请返回主菜单");
            return;
        }
        slotMode = SlotMode.None;
        pendingOverwrite = 0;
        isOpen = false;
        if (panel != null) panel.SetActive(false);
        if (slotPanel != null) slotPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    private void OnDisable() { Time.timeScale = 1f; }
    private void SaveGame() { OpenSlotPanel(SlotMode.Save); }
    private void OpenSlots() { OpenSlotPanel(SlotMode.Load); }

    private void OpenSlotPanel(SlotMode mode)
    {
        if (!isOpen || isSaving) return;
        if (slotPanel == null)
        {
            SetHint("未绑定槽位面板，请检查 PauseMenu 的 Slot Panel。");
            return;
        }
        slotMode = mode;
        pendingOverwrite = 0;
        slotPanel.SetActive(true);
        RefreshSlots();
        SetHint(mode == SlotMode.Save
            ? "选择保存槽位；已有存档需要再次点击确认覆盖。"
            : "选择要读取的存档");
    }

    private void CloseSlots()
    {
        slotMode = SlotMode.None;
        pendingOverwrite = 0;
        if (slotPanel != null) slotPanel.SetActive(false);
        SetHint("按 ESC 继续游戏");
    }

    private void OnSlotClicked(int slot)
    {
        if (!isOpen || isSaving || slotPanel == null || !slotPanel.activeInHierarchy ||
            slot < 1 || slot > SaveSystem.SlotCount) return;
        if (slotMode == SlotMode.Load)
        {
            LoadSlot(slot);
            return;
        }
        if (slotMode != SlotMode.Save) return;
        if (SaveSystem.Exists(slot))
        {
            if (pendingOverwrite != slot)
            {
                pendingOverwrite = slot;
                overwriteReadyAt = Time.unscaledTime + 0.35f;
                RefreshSlots();
                SetHint("槽位 " + slot + " 已有存档。再次点击该槽位确认覆盖，关闭可取消。");
                return;
            }
            if (Time.unscaledTime < overwriteReadyAt) return;
        }
        SaveToSlot(slot);
    }

    private void SaveToSlot(int slot)
    {
        isSaving = true;
        pendingOverwrite = 0;
        try
        {
            if (SaveSystem.Save(slot))
            {
                CloseSlots();
                SetHint("已保存到槽位 " + slot + "（" + System.DateTime.Now.ToString("HH:mm") + "）");
            }
            else
            {
                string error = SaveSystem.LastError ?? "请检查 Console 中的保存错误";
                RefreshSlots();
                SetHint("保存失败：" + error);
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
            RefreshSlots();
            SetHint("保存失败，请检查 Console：" + ex.Message);
        }
        finally { isSaving = false; }
    }

    private void RefreshSlots()
    {
        for (int i = 0; slotButtons != null && i < slotButtons.Length; i++)
        {
            int slot = i + 1;
            bool valid = slot <= SaveSystem.SlotCount;
            bool has = valid && SaveSystem.Exists(slot);
            var data = has ? SaveSystem.Peek(slot) : null;
            bool usable = has && SaveSystem.CanLoad(slot, out _);
            if (slotButtons[i] != null)
                slotButtons[i].interactable = valid &&
                    (slotMode == SlotMode.Save || (slotMode == SlotMode.Load && usable));
            if (slotLabels == null || i >= slotLabels.Length || slotLabels[i] == null) continue;
            // 与主菜单统一读取精确金额；损坏的字段不会抛到 UI。
            string description = !has ? "空存档" : SaveSystem.Describe(slot);
            string suffix = has && data != null && !usable ? "（不可读取）" : "";
            if (slotMode == SlotMode.Save && pendingOverwrite == slot)
                suffix += "【再次点击确认覆盖】";
            slotLabels[i].text = "槽位 " + slot + "　" + description + suffix;
        }
    }

    private void LoadSlot(int slot)
    {
        if (!SaveSystem.Exists(slot)) return;
        if (!SaveSystem.CanLoad(slot, out string error))
        {
            SetHint("无法读取：" + error);
            return;
        }
        var data = SaveSystem.Peek(slot);
        if (data == null)
        {
            SetHint("无法读取存档");
            return;
        }
        if (data.modeDays != Kurumi.Core.GameMode.Selected ||
            data.style != (int)Kurumi.Core.GameMode.CurrentStyle)
        {
            SetHint("不同模式的存档请返回主菜单读取");
            return;
        }
        if (SaveSystem.Load(slot)) Resume();
        else SetHint("读取失败：" + (SaveSystem.LastError ?? "未知错误"));
    }

    private void BackToMainMenu()
    {
        Time.timeScale = 1f;
        MenuReturn.FromPause = true;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetHint(string text)
    {
        bool inSlotPanel = slotPanel != null && slotPanel.activeInHierarchy;
        if (hintText != null) hintText.text = inSlotPanel ? "" : text;
        if (slotHintText != null) slotHintText.text = inSlotPanel ? text : "";
    }
}
