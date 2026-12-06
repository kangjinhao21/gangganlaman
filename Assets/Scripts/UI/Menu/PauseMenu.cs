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

    [Header("主菜单按钮")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button saveButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;

    [Header("读档槽位")]
    [SerializeField] private GameObject slotPanel;
    [SerializeField] private Button[] slotButtons = new Button[SaveSystem.SlotCount];
    [SerializeField] private TMP_Text[] slotLabels = new TMP_Text[SaveSystem.SlotCount];
    [SerializeField] private Button closeSlotButton;

    [Header("配置")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private bool isOpen;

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
        if (closeSlotButton != null) closeSlotButton.onClick.AddListener(() => slotPanel.SetActive(false));

        for (int i = 0; i < slotButtons.Length; i++)
        {
            int slot = i + 1;
            if (slotButtons[i] != null) slotButtons[i].onClick.AddListener(() => LoadSlot(slot));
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
        if (isOpen) Resume();
        else Open();
    }

    public void Open()
    {
        isOpen = true;
        if (panel != null) panel.SetActive(true);
        if (slotPanel != null) slotPanel.SetActive(false);
        Time.timeScale = 0f;
        SetHint("按 ESC 继续游戏");
    }

    public void Resume()
    {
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
        if (slotPanel == null) return;

        slotPanel.SetActive(true);
        RefreshSlots();

        // 不再固定写槽位 1：优先写第一个空槽，三个都满了才覆盖最近保存的那个
        int slot = SaveSystem.NextSaveSlot();
        if (SaveSystem.Save(slot))
        {
            RefreshSlots();
            SetHint("已保存到槽位 " + slot + "（" + System.DateTime.Now.ToString("HH:mm") + "）");
        }
        else
        {
            SetHint("保存失败：" + (SaveSystem.LastError ?? "没有找到游戏数据"));
        }
    }

    private void OpenSlots()
    {
        if (slotPanel == null) return;

        slotPanel.SetActive(true);
        RefreshSlots();
        SetHint("选择要读取的存档");
    }

    private void RefreshSlots()
    {
        for (int i = 0; i < slotButtons.Length; i++)
        {
            int slot = i + 1;
            bool has = SaveSystem.Exists(slot);
            bool usable = has && SaveSystem.CanLoad(slot, out _);

            if (slotButtons[i] != null) slotButtons[i].interactable = usable;
            if (slotLabels[i] != null)
                slotLabels[i].text = "槽位 " + slot + "　" + SaveSystem.Describe(slot) + (has && !usable ? "（旧版存档）" : "");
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

        Time.timeScale = 1f;
        pendingSlot = slot;
        SceneManager.sceneLoaded += OnSceneLoadedAfterLoad;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private static int pendingSlot;

    private static void OnSceneLoadedAfterLoad(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnSceneLoadedAfterLoad;
        if (pendingSlot <= 0) return;

        SaveSystem.LoadDeferred(pendingSlot);
        pendingSlot = 0;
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
        if (hintText != null) hintText.text = text;
    }
}
