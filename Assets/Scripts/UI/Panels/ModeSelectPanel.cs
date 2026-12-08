using System;
using Kurumi.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 开始菜单的「选择天数模式」面板。
    /// 结构在场景里（Canvas/主菜单面板/模式选择），本脚本只负责填文字和响应点击。
    /// </summary>
    public class ModeSelectPanel : MonoBehaviour
    {
        private static ModeSelectPanel instance;

        [SerializeField] private GameObject visibleRoot;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text tipText;
        [SerializeField] private Button[] modeButtons;
        [SerializeField] private TMP_Text[] modeLabels;
        [SerializeField] private Button cancelButton;

        private Action<int> onPicked;

        public static ModeSelectPanel Instance => instance;

        private void Awake()
        {
            instance = this;
            if (visibleRoot == null) visibleRoot = gameObject;
            visibleRoot.SetActive(false);

            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveAllListeners();
                cancelButton.onClick.AddListener(Close);
            }

            if (modeButtons != null)
            {
                for (int i = 0; i < modeButtons.Length; i++)
                {
                    int index = i;
                    if (modeButtons[i] == null) continue;
                    modeButtons[i].onClick.RemoveAllListeners();
                    modeButtons[i].onClick.AddListener(() => PickIndex(index));
                }
            }
        }

        public static void Show(Action<int> picked)
        {
            if (instance == null)
            {
                Debug.LogWarning("[ModeSelect] 场景里没有 ModeSelectPanel，跳过模式选择直接开局");
                picked?.Invoke(GameMode.Selected);
                return;
            }

            instance.onPicked = picked;
            instance.Refresh();
            instance.visibleRoot.SetActive(true);
            Debug.Log("[ModeSelect] 天数模式面板已打开，已解锁：" +
                      string.Join("/", Array.FindAll(GameMode.Order, GameMode.IsUnlocked)));
        }

        private void Refresh()
        {
            if (titleText != null) titleText.text = "选择天数模式";
            if (tipText != null) tipText.text = "通关一档会解锁下一档，挑战更久的天数";

            for (int i = 0; i < GameMode.Order.Length; i++)
            {
                int days = GameMode.Order[i];
                bool unlocked = GameMode.IsUnlocked(days);

                if (modeLabels != null && i < modeLabels.Length && modeLabels[i] != null)
                {
                    modeLabels[i].text = unlocked
                        ? GameMode.Label(days) + (days == GameMode.Selected ? "(上次选择)" : string.Empty)
                        : GameMode.Label(days) + "  (未解锁)";
                    modeLabels[i].color = unlocked
                        ? new Color(0.98f, 0.94f, 0.86f, 1f)
                        : new Color(0.40f, 0.36f, 0.33f, 1f);
                }

                if (modeButtons != null && i < modeButtons.Length && modeButtons[i] != null)
                {
                    modeButtons[i].interactable = unlocked;
                }
            }
        }

        private void PickIndex(int index)
        {
            if (index < 0 || index >= GameMode.Order.Length) return;
            int days = GameMode.Order[index];
            if (!GameMode.IsUnlocked(days)) return;

            GameMode.Select(days);
            Close();
            onPicked?.Invoke(days);
        }

        private void Close()
        {
            if (visibleRoot != null) visibleRoot.SetActive(false);
        }
    }
}
