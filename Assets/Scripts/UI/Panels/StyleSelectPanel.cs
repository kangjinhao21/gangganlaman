using System;
using Kurumi.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 选完天数之后弹出的「模式选择」：普通模式 / 宝宝模式 / ALL IN。
    /// 结构放在场景里（Canvas/主菜单面板/模式风格选择），这里只负责显隐和回调。
    /// </summary>
    public class StyleSelectPanel : MonoBehaviour
    {
        private static StyleSelectPanel instance;

        [SerializeField] private GameObject visibleRoot;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text tipText;
        [SerializeField] private Button normalButton;
        [SerializeField] private TMP_Text normalLabel;
        [SerializeField] private Button babyButton;
        [SerializeField] private TMP_Text babyLabel;
        [SerializeField] private Button allInButton;
        [SerializeField] private TMP_Text allInLabel;
        [SerializeField] private Button cancelButton;

        private Action<GameMode.Style> onPicked;

        public static StyleSelectPanel Instance => instance;

        private void Awake()
        {
            instance = this;
            if (visibleRoot == null) visibleRoot = gameObject;
            visibleRoot.SetActive(false);

            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveAllListeners();
                cancelButton.onClick.AddListener(Cancel);
            }

            if (normalButton != null)
            {
                normalButton.onClick.RemoveAllListeners();
                normalButton.onClick.AddListener(() => Pick(GameMode.Style.Normal));
            }

            if (babyButton != null)
            {
                babyButton.onClick.RemoveAllListeners();
                babyButton.onClick.AddListener(() => Pick(GameMode.Style.Baby));
            }

            if (allInButton != null)
            {
                allInButton.onClick.RemoveAllListeners();
                allInButton.onClick.AddListener(() => Pick(GameMode.Style.AllIn));
            }
        }

        /// <summary>回调参数是玩家最终选择的风格。</summary>
        public static void Show(Action<GameMode.Style> picked)
        {
            if (instance == null)
            {
                Debug.LogWarning("[StyleSelect] 场景里没有 StyleSelectPanel，按普通模式开局");
                picked?.Invoke(GameMode.Style.Normal);
                return;
            }

            instance.onPicked = picked;
            instance.Refresh();
            instance.visibleRoot.SetActive(true);
        }

        private void Refresh()
        {
            bool unlocked = GameMode.BabyUnlocked;
            var current = GameMode.CurrentStyle;

            if (titleText != null) titleText.text = "选择模式";
            if (tipText != null) tipText.text = "宝宝模式直接告诉你事件的影响和真假哦\nALL IN 不会结算清仓，股票持续涨跌";

            if (normalLabel != null)
                normalLabel.text = "普通模式" + (current == GameMode.Style.Normal ? "(上次选择)" : string.Empty);

            if (babyLabel != null)
            {
                babyLabel.text = unlocked
                    ? "宝宝模式" + (current == GameMode.Style.Baby ? "(上次选择)" : string.Empty)
                    : "宝宝模式(玩过一局后解锁)";
                babyLabel.color = unlocked
                    ? new Color(0.98f, 0.94f, 0.86f, 1f)
                    : new Color(0.40f, 0.36f, 0.33f, 1f);
            }

            if (allInLabel != null)
            {
                allInLabel.text = unlocked
                    ? "ALL IN" + (current == GameMode.Style.AllIn ? "(上次选择)" : string.Empty)
                    : "ALL IN(玩过一局后解锁)";
                allInLabel.color = unlocked
                    ? new Color(0.98f, 0.94f, 0.86f, 1f)
                    : new Color(0.40f, 0.36f, 0.33f, 1f);
            }

            if (babyButton != null) babyButton.interactable = unlocked;
            if (allInButton != null) allInButton.interactable = unlocked;
        }

        private void Pick(GameMode.Style style)
        {
            if (style != GameMode.Style.Normal && !GameMode.BabyUnlocked) return;

            GameMode.SetStyle(style);
            Close();
            onPicked?.Invoke(style);
        }

        private void Cancel()
        {
            Close();
        }

        private void Close()
        {
            if (visibleRoot != null) visibleRoot.SetActive(false);
        }
    }
}
