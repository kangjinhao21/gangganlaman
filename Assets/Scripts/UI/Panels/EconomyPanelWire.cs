using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 运行时把右列的「贷款 / 杠杆」按钮接到面板上。
    /// 场景里的持久监听容易在合并/重开场景时丢，这里每次 Awake 都重新绑一次。
    /// </summary>
    public class EconomyPanelWire : MonoBehaviour
    {
        [SerializeField] private Button loanButton;
        [SerializeField] private Button leverageButton;

        private void Awake()
        {
            if (loanButton == null) loanButton = FindButton("贷款按钮");
            if (leverageButton == null) leverageButton = FindButton("杠杆按钮");

            // 贷款 / 杠杆只属于 ALL IN 模式，其他模式直接把入口藏掉
            bool allIn = Kurumi.Core.GameMode.IsAllIn;
            if (loanButton != null) loanButton.gameObject.SetActive(allIn);
            if (leverageButton != null) leverageButton.gameObject.SetActive(allIn);
            if (!allIn) return;

            Bind(loanButton, LoanPanel.ShowPanel);
            Bind(leverageButton, LeveragePanel.ShowPanel);
        }

        private static void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        private static Button FindButton(string name)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t.name != name) continue;
                var b = t.GetComponent<Button>();
                if (b != null) return b;
            }
            return null;
        }
    }
}
