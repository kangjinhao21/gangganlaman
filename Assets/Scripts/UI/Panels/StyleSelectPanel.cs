using System;
using Kurumi.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 选完天数之后弹出的「模式选择」：普通模式 / 宝宝模式。
    /// 结构放在场景里(Canvas/主菜单面板/模式风格选择），这里只负责显隐和回调。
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
        [SerializeField] private Button cancelButton;

        private Action<bool> onPicked;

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
                normalButton.onClick.AddListener(() => Pick(false));
            }

            if (babyButton != null)
            {
                babyButton.onClick.RemoveAllListeners();
                babyButton.onClick.AddListener(() => Pick(true));
            }
        }

        /// <summary>回调参数 true 表示宝宝模式。</summary>
        public static void Show(Action<bool> picked)
        {
            if (instance == null)
            {
                Debug.LogWarning("[StyleSelect] 场景里没有 StyleSelectPanel，按普通模式开局");
                picked?.Invoke(false);
                return;
            }

            instance.onPicked = picked;
            instance.Refresh();
            instance.visibleRoot.SetActive(true);
        }

        private void Refresh()
        {
            bool babyUnlocked = GameMode.BabyUnlocked;

            if (titleText != null) titleText.text = "选择模式";
            if (tipText != null) tipText.text = "宝宝模式会直接告诉你事件的影响和真假哦";

            if (normalLabel != null)
                normalLabel.text = "普通模式" + (GameMode.IsBaby ? string.Empty : "(上次选择)");

            if (babyLabel != null)
            {
                babyLabel.text = babyUnlocked
                    ? "宝宝模式" + (GameMode.IsBaby ? "(上次选择)" : string.Empty)
                    : "宝宝模式(玩过一局后解锁)";
                babyLabel.color = babyUnlocked
                    ? new Color(0.98f, 0.94f, 0.86f, 1f)
                    : new Color(0.40f, 0.36f, 0.33f, 1f);
            }

            if (babyButton != null) babyButton.interactable = babyUnlocked;
        }

        private void Pick(bool baby)
        {
            if (baby && !GameMode.BabyUnlocked) return;

            GameMode.SetBaby(baby);
            Close();
            onPicked?.Invoke(baby);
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
