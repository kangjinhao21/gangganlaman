using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Kurumi.Save;

/// <summary>
/// 开始菜单：新游戏 / 继续（读最近存档）/ 读档 / 退出。
/// 面板和按钮都在 MainMenu 场景里手工搭好，这里只接线。
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Header("主按钮")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private TMP_Text continueLabel;
    [SerializeField] private TMP_Text hintText;

    [Header("读档槽位")]
    [SerializeField] private GameObject slotPanel;
    [SerializeField] private Button[] slotButtons = new Button[SaveSystem.SlotCount];
    [SerializeField] private TMP_Text[] slotLabels = new TMP_Text[SaveSystem.SlotCount];
    [SerializeField] private Button closeSlotButton;

    [Header("通关后换用的背景")]
    [Tooltip("主菜单背景图（平时用白天房间图）")]
    [SerializeField] private Image backgroundImage;
    [Tooltip("通关一次后换成的图；留空则保持原背景")]
    [SerializeField] private Sprite victoryBackground;

    private void Awake()
    {
        Time.timeScale = 1f;

        if (slotPanel != null) slotPanel.SetActive(false);

        if (newGameButton != null) newGameButton.onClick.AddListener(StartNewGame);
        if (continueButton != null) continueButton.onClick.AddListener(ContinueGame);
        if (loadButton != null) loadButton.onClick.AddListener(OpenSlots);
        if (quitButton != null) quitButton.onClick.AddListener(QuitGame);
        if (closeSlotButton != null) closeSlotButton.onClick.AddListener(() => slotPanel.SetActive(false));

        for (int i = 0; i < slotButtons.Length; i++)
        {
            int slot = i + 1;
            if (slotButtons[i] != null) slotButtons[i].onClick.AddListener(() => LoadSlot(slot));
        }

        RefreshContinue();
    }

    private void Start()
    {
        RefreshContinue();
        ApplyVictoryBackground();

        if (MenuReturn.FromPause && hintText != null)
            hintText.text = "已返回主菜单";
        MenuReturn.FromPause = false;
    }

    /// <summary>通关过一次之后，主菜单永久用胜利背景。</summary>
    private void ApplyVictoryBackground()
    {
        if (backgroundImage == null || victoryBackground == null) return;
        if (PlayerPrefs.GetInt(GameResultPanel.MainMenuVictoryKey, 0) == 0) return;

        backgroundImage.sprite = victoryBackground;
        backgroundImage.color = Color.white;
    }

    private void RefreshContinue()
    {
        int latest = SaveSystem.LatestSlot();
        bool hasSave = latest > 0 && SaveSystem.CanLoad(latest, out _);

        if (continueButton != null) continueButton.interactable = hasSave;
        if (continueLabel != null)
            continueLabel.text = hasSave ? "继续游戏（槽位 " + latest + "）" : "继续游戏";
    }

    private void StartNewGame()
    {
        MenuReturn.LoadGame();
    }

    private void ContinueGame()
    {
        int latest = SaveSystem.LatestSlot();
        if (latest <= 0) return;

        LoadSlot(latest);
    }

    private void OpenSlots()
    {
        if (slotPanel == null) return;

        slotPanel.SetActive(true);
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
            if (hintText != null) hintText.text = "无法读取：" + error;
            return;
        }

        pendingSlot = slot;
        SceneManager.sceneLoaded += OnGameSceneLoaded;
        SceneManager.LoadScene(MenuReturn.GameSceneName);
    }

    private static int pendingSlot;

    private static void OnGameSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnGameSceneLoaded;
        if (pendingSlot <= 0) return;

        SaveSystem.LoadDeferred(pendingSlot);
        pendingSlot = 0;
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
