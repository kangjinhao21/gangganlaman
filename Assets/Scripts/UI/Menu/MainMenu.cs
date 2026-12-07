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

    [Header("视觉统一（留空自动读 Resources/UI 下的默认图）")]
    [SerializeField] private Sprite warmButtonSprite;
    [SerializeField] private Sprite warmPanelSprite;
    [Tooltip("主菜单平时用的背景；留空则读 Resources/UI/bg_room（和游戏内同一个房间）")]
    [SerializeField] private Sprite dayBackgroundSprite;

    private TMP_Text[] deleteLabels;
    private Button[] deleteButtons;
    private bool deleteBound;
    private int pendingDeleteSlot;
    private float deleteConfirmUntil;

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

        BuildDeleteButtons();
        ApplyWarmSkin();

        RefreshContinue();
    }

    private void Update()
    {
        if (pendingDeleteSlot <= 0 || Time.unscaledTime < deleteConfirmUntil) return;

        pendingDeleteSlot = 0;
        RefreshDeleteLabels();
    }

    private void Start()
    {
        RefreshContinue();
        ApplyVictoryBackground();

        if (MenuReturn.FromPause && hintText != null)
            hintText.text = "已返回主菜单";
        MenuReturn.FromPause = false;
    }

    /// <summary>通关过一次之后，主菜单永久用胜利背景；平时用和游戏同一个房间背景。</summary>
    private void ApplyVictoryBackground()
    {
        if (backgroundImage == null) return;

        if (PlayerPrefs.GetInt(GameResultPanel.MainMenuVictoryKey, 0) != 0 && victoryBackground != null)
        {
            backgroundImage.sprite = victoryBackground;
            backgroundImage.color = Color.white;
            return;
        }

        // 未通关：和游戏内保持同一种画风（像素房间）
        Sprite day = dayBackgroundSprite != null
            ? dayBackgroundSprite
            : Resources.Load<Sprite>("UI/bg_room");

        if (day != null)
        {
            backgroundImage.sprite = day;
            backgroundImage.color = Color.white;
        }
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

        RefreshDeleteLabels();
    }

    /// <summary>在每个槽位左侧克隆一个"删除"按钮（不依赖预制体改动）。</summary>
    private void BuildDeleteButtons()
    {
        if (slotButtons == null || slotButtons.Length == 0) return;
        if (deleteBound) return;
        deleteBound = true;

        deleteButtons = new Button[slotButtons.Length];
        deleteLabels = new TMP_Text[slotButtons.Length];

        for (int i = 0; i < slotButtons.Length; i++)
        {
            Button source = slotButtons[i];
            if (source == null || source.transform.parent == null) continue;

            GameObject clone = Instantiate(source.gameObject, source.transform.parent);
            clone.name = "删除槽位" + (i + 1);

            RectTransform srcRt = (RectTransform)source.transform;
            RectTransform rt = (RectTransform)clone.transform;
            rt.anchorMin = srcRt.anchorMin;
            rt.anchorMax = srcRt.anchorMax;
            rt.pivot = srcRt.pivot;
            rt.anchoredPosition = srcRt.anchoredPosition + new Vector2(-(srcRt.rect.width * 0.5f + 56f), 0f);
            rt.sizeDelta = new Vector2(96f, srcRt.rect.height);

            Button button = clone.GetComponent<Button>();
            int slot = i + 1;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => OnDeleteClicked(slot));

            TMP_Text label = clone.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = "删除";

            deleteButtons[i] = button;
            deleteLabels[i] = label;
        }

        RefreshDeleteLabels();
    }

    private void OnDeleteClicked(int slot)
    {
        if (!SaveSystem.Exists(slot)) return;

        // 二次确认：3 秒内再点一次才真的删
        if (pendingDeleteSlot == slot && Time.unscaledTime < deleteConfirmUntil)
        {
            pendingDeleteSlot = 0;
            if (SaveSystem.Delete(slot))
            {
                if (hintText != null) hintText.text = "已删除槽位 " + slot;
                OpenSlots();
                RefreshContinue();
            }
            else if (hintText != null)
            {
                hintText.text = "删除失败：" + (SaveSystem.LastError ?? "未知原因");
            }
            return;
        }

        pendingDeleteSlot = slot;
        deleteConfirmUntil = Time.unscaledTime + 3f;
        RefreshDeleteLabels();
    }

    private void RefreshDeleteLabels()
    {
        if (deleteButtons == null) return;

        for (int i = 0; i < deleteButtons.Length; i++)
        {
            int slot = i + 1;
            bool has = SaveSystem.Exists(slot);

            if (deleteButtons[i] != null) deleteButtons[i].interactable = has;
            if (deleteLabels[i] == null) continue;

            if (!has) deleteLabels[i].text = "—";
            else if (pendingDeleteSlot == slot && Time.unscaledTime < deleteConfirmUntil) deleteLabels[i].text = "确认删除";
            else deleteLabels[i].text = "删除";
        }
    }

    /// <summary>把主菜单的按钮/面板换成和游戏内一致的暖色奶油风。</summary>
    private void ApplyWarmSkin()
    {
        if (warmButtonSprite == null) warmButtonSprite = Resources.Load<Sprite>("UI/btn_warm");
        if (warmPanelSprite == null) warmPanelSprite = Resources.Load<Sprite>("UI/panel_warm");

        Color dark = new Color(0.29f, 0.16f, 0.13f, 1f);

        Button[] buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Button b in buttons)
        {
            if (b == null) continue;
            Image img = b.targetGraphic as Image;
            if (img == null || warmButtonSprite == null) continue;

            img.sprite = warmButtonSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = Color.white;

            foreach (TMP_Text t in b.GetComponentsInChildren<TMP_Text>(true)) t.color = dark;

            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.97f, 0.92f, 1f);
            cb.pressedColor = new Color(0.92f, 0.86f, 0.80f, 1f);
            cb.disabledColor = new Color(0.72f, 0.68f, 0.66f, 0.55f);
            b.colors = cb;
        }

        if (warmPanelSprite == null) return;

        Image[] images = Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Image img in images)
        {
            if (img == null || img.sprite == null) continue;
            string n = img.gameObject.name;
            if (n == "窗口" || n == "读档面板")
            {
                img.sprite = warmPanelSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = Color.white;
            }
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
