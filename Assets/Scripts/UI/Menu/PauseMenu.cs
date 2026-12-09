using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Kurumi.Save;

/// <summary>
/// 游戏内暂停菜单：ESC 开关，提供继续 / 保存 / 读取 / 返回主菜单。
/// 面板本身是场景里手工搭好的，这个脚本只负责开关和按钮回调。
/// </summary>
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

    // 同一套槽位按钮，根据入口决定保存或读取。
    private enum SlotMode { None, Save, Load }
    private SlotMode slotMode;
    private int pendingOverwrite;
    private float overwriteReadyAt;
    private bool isSaving;

    public bool IsOpen => isOpen;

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
        // 结算/结局面板在显示时，ESC 不应该再弹出暂停菜单
        if (GameResultPanel.AnyShown || GameSession.IsOver) return;

#if ENABLE_INPUT_SYSTEM
        // 本工程 Active Input Handling 设为 Input System，读旧版 Input 会抛异常
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Toggle();
#else
        if (Input.GetKeyDown(KeyCode.Escape)) Toggle();
#endif
    }

    public void Toggle()
    {
        // 结局面板已经出现 / 本局已终局时，暂停菜单不该再叠上去（ESC 走 Update 有同样的守卫，
        // 这里再挡一次，防止别的代码直接调 Toggle/Open）。
        if (!isOpen && (GameResultPanel.AnyShown || GameSession.IsOver)) return;
        // ESC 先退出槽位选择，再退出暂停菜单。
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

    private void OnDisable()
    {
        Time.timeScale = 1f;
    }

    private void SaveGame()
    {
        OpenSlotPanel(SlotMode.Save);
    }

    private void OpenSlots()
    {
        OpenSlotPanel(SlotMode.Load);
    }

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

        // 只对玩家选中的槽位写入；占用槽位必须单独确认。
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

            // 暂停时 timeScale 为 0，因此使用不受暂停影响的时间。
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
            // 沿用原有 A、B 完整快照及保存条件检查。
            if (SaveSystem.Save(slot))
            {
                CloseSlots();
                SetHint("已保存到槽位 " + slot + "（" + System.DateTime.Now.ToString("HH:mm") + "）");
            }
            else
            {
                // 刷新列表也会校验存档，先保留本次保存的错误。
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
        finally
        {
            isSaving = false;
        }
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

            // 保存模式允许空槽和旧档槽；读取模式只允许有效存档。
            if (slotButtons[i] != null)
                slotButtons[i].interactable = valid &&
                    (slotMode == SlotMode.Save || (slotMode == SlotMode.Load && usable));

            if (slotLabels == null || i >= slotLabels.Length || slotLabels[i] == null) continue;
            string description = !has ? "空存档" : data == null ? "文件无法读取" :
                "第 " + data.day + " 天　现金 " + data.money.ToString("0.00") + "　" + data.savedAt;
            string suffix = has && data != null && !usable ? "（不可读取）" : "";
            if (slotMode == SlotMode.Save && pendingOverwrite == slot)
                suffix += "【再次点击确认覆盖】";
            slotLabels[i].text = "槽位 " + slot + "　" + description + suffix;
        }
    }

    private void LoadSlot(int slot)
    {
        if (!SaveSystem.Exists(slot))
            return;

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

        // 不同模式需要重新初始化场景。
        if (data.modeDays != Kurumi.Core.GameMode.Selected ||
            data.style != (int)Kurumi.Core.GameMode.CurrentStyle)
        {
            SetHint("不同模式的存档请返回主菜单读取");
            return;
        }

        // 保持暂停状态，直接执行读档事务。
        if (SaveSystem.Load(slot))
        {
            Resume();
        }
        else
        {
            SetHint(
                "读取失败：" +
                (SaveSystem.LastError ?? "未知错误"));
        }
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
        bool inSlotPanel = slotPanel != null &&
                           slotPanel.activeInHierarchy;

        if (hintText != null)
            hintText.text = inSlotPanel ? "" : text;

        if (slotHintText != null)
            slotHintText.text = inSlotPanel ? text : "";
    }
}

