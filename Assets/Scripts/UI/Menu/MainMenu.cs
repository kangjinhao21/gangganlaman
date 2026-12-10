using System;
using Kurumi.Save;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>开始菜单：新游戏 / 继续 / 读档 / 退出，以及读档槽位的展示与删除入口。</summary>
    public class MainMenu : MonoBehaviour
    {
        [Header("按钮")]
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button quitButton;

        [Header("文本")]
        [SerializeField] private TMP_Text continueLabel;
        [SerializeField] private TMP_Text hintText;

        [Header("读档槽位")]
        [SerializeField] private GameObject slotPanel;
        [SerializeField] private Button[] slotButtons = new Button[SaveSystem.SlotCount];
        [SerializeField] private TMP_Text[] slotLabels = new TMP_Text[SaveSystem.SlotCount];
        [SerializeField] private Button closeSlotButton;

        [Header("通关后换用的背景")]
        [Tooltip("主菜单背景图(平时用场景里摆好的那张)")]
        [SerializeField] private Image backgroundImage;
        [Tooltip("通关一次后换成的图；留空则保持原背景")]
        [SerializeField] private Sprite victoryBackground;

        [Header("Mode")]
        [SerializeField] private TMP_Text modeLabel;

        private void Awake()
        {
            Time.timeScale = 1f;
            SaveSystem.PendingRestore = false;
            pendingSlot = 0;
            SceneManager.sceneLoaded -= OnGameSceneLoaded;

            if (slotPanel != null) slotPanel.SetActive(false);
            if (newGameButton != null) newGameButton.onClick.AddListener(StartNewGame);
            if (continueButton != null) continueButton.onClick.AddListener(ContinueGame);
            if (loadButton != null) loadButton.onClick.AddListener(OpenSlots);
            if (quitButton != null) quitButton.onClick.AddListener(QuitGame);

            RefreshModeLabel();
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
                continueLabel.text = hasSave ? "继续游戏 (槽位 " + latest + ")" : "继续游戏";
        }

        private bool skipModePanel;

        public void StartNewGameWithChosenMode()
        {
            skipModePanel = true;
            StartNewGame();
        }

        private void StartNewGame()
        {
            if (SaveSystem.PendingRestore) return;
            if (!skipModePanel)
            {
                if (Kurumi.Core.GameMode.HasUnlockedBeyondDefault)
                {
                    Kurumi.UI.ModeSelectPanel.Show(OnDaysChosen);
                    return;
                }
                if (Kurumi.Core.GameMode.BabyUnlocked)
                {
                    Kurumi.UI.StyleSelectPanel.Show(OnStyleChosen);
                    return;
                }
                Kurumi.Core.GameMode.SetBaby(false);
            }
            skipModePanel = false;
            BeginRun();
        }

        private void OnDaysChosen(int days)
        {
            if (!Kurumi.Core.GameMode.BabyUnlocked)
            {
                Kurumi.Core.GameMode.SetBaby(false);
                StartNewGameWithChosenMode();
                return;
            }
            Kurumi.UI.StyleSelectPanel.Show(OnStyleChosen);
        }

        private void OnStyleChosen(Kurumi.Core.GameMode.Style style)
        {
            Kurumi.Core.GameMode.SetStyle(style);
            StartNewGameWithChosenMode();
        }

        private void BeginRun()
        {
            Kurumi.Core.GameMode.MarkPlayed();
            Kurumi.Core.NewRunReset.PrepareNewRun();
            MenuReturn.LoadGame();
        }

        private void ContinueGame()
        {
            int latest = SaveSystem.LatestSlot();
            if (latest <= 0) return;
            LoadSlot(latest);
        }

        public void RefreshSlots()
        {
            RefreshContinue();
            RefreshSlotLines();
        }

        private void OpenSlots()
        {
            if (slotPanel == null) return;
            slotPanel.SetActive(true);
            RefreshSlotLines();
            if (hintText != null) hintText.text = "右键槽位可删除存档";
        }

        private void RefreshSlotLines()
        {
            if (slotButtons == null) return;
            for (int i = 0; i < slotButtons.Length; i++)
            {
                int slot = i + 1;
                bool has = SaveSystem.Exists(slot);
                bool usable = has && SaveSystem.CanLoad(slot, out _);
                if (slotButtons[i] != null) slotButtons[i].interactable = usable;
                if (slotLabels != null && i < slotLabels.Length && slotLabels[i] != null)
                    slotLabels[i].text = "槽位 " + slot + "　" + SaveSystem.Describe(slot) + (has && !usable ? " (不兼容或损坏)" : "");
            }
        }

        private void LoadSlot(int slot)
        {
            if (SaveSystem.PendingRestore || !SaveSystem.Exists(slot)) return;
            if (!SaveSystem.CanLoad(slot, out string error))
            {
                if (hintText != null) hintText.text = "无法读取：" + error;
                return;
            }
            var data = SaveSystem.Peek(slot);
            if (data == null)
            {
                if (hintText != null) hintText.text = "存档读取失败";
                return;
            }
            // 模式必须在场景 Awake 之前确定。
            if (!Kurumi.Core.GameMode.TryRestoreRunMode(
                data.modeDays, (Kurumi.Core.GameMode.Style)data.style))
            {
                if (hintText != null) hintText.text = "存档模式无效";
                return;
            }
            try
            {
                // 清除上一局状态，再标记此次加载是读档。
                Kurumi.Core.NewRunReset.PrepareNewRun();
                SaveSystem.PendingRestore = true;
                pendingSlot = slot;
                SceneManager.sceneLoaded -= OnGameSceneLoaded;
                SceneManager.sceneLoaded += OnGameSceneLoaded;
                Time.timeScale = 0f;
                SceneManager.LoadScene(MenuReturn.GameSceneName);
            }
            catch (Exception ex)
            {
                SceneManager.sceneLoaded -= OnGameSceneLoaded;
                pendingSlot = 0;
                SaveSystem.PendingRestore = false;
                Time.timeScale = 1f;
                Debug.LogException(ex);
                if (hintText != null) hintText.text = "无法进入读档场景：" + ex.Message;
            }
        }

        private static int pendingSlot;

        private static void OnGameSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != MenuReturn.GameSceneName) return;
            SceneManager.sceneLoaded -= OnGameSceneLoaded;
            int slot = pendingSlot;
            pendingSlot = 0;
            if (slot <= 0)
            {
                SaveSystem.PendingRestore = false;
                Time.timeScale = 1f;
                return;
            }
            SaveSystem.LoadDeferred(slot);
        }

        private void Update()
        {
            if (SaveSystem.PendingRestore) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.mKey.wasPressedThisFrame)
            {
                Kurumi.Core.GameMode.CycleNext();
                RefreshModeLabel();
            }
        }

        private void RefreshModeLabel()
        {
            var unlocked = new System.Text.StringBuilder();
            foreach (int days in Kurumi.Core.GameMode.Order)
            {
                if (!Kurumi.Core.GameMode.IsUnlocked(days)) continue;
                if (unlocked.Length > 0) unlocked.Append("/");
                unlocked.Append(Kurumi.Core.GameMode.Label(days));
            }
            string text = "模式：" + Kurumi.Core.GameMode.Label(Kurumi.Core.GameMode.Selected)
                        + " (按 M 切换) | 已解锁 " + unlocked;
            if (modeLabel != null) modeLabel.text = text;
            else if (hintText != null) hintText.text = text;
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
}
