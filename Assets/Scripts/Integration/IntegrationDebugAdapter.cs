using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.Integration
{
    [DefaultExecutionOrder(150)]
    public sealed class IntegrationDebugAdapter : MonoBehaviour
    {
        [SerializeField] private StockDebug legacyDebug;
        [SerializeField] private StockController economy;
        [SerializeField] private GameBridge bridge;
        [SerializeField] private Button addButton;
        [SerializeField] private Button priceButton;
        [SerializeField] private Button settleButton;
        [SerializeField] private int addAmount = 100;
        [SerializeField] private float debugMultiplier = 1.1f;
        private bool bound;

        private void OnEnable()
        {
            if (!legacyDebug || legacyDebug.enabled || !economy || !bridge ||
                !addButton || !priceButton || !settleButton)
            {
                Debug.LogError("[Integration] Disable legacy StockDebug only in this integration scene and bind its adapter.", this);
                enabled = false;
                return;
            }
            addButton.onClick.AddListener(AddMoney);
            priceButton.onClick.AddListener(ChangePrice);
            settleButton.onClick.AddListener(EndDay);
            bound = true;
        }

        private void OnDisable()
        {
            if (!bound) return;
            if (addButton) addButton.onClick.RemoveListener(AddMoney);
            if (priceButton) priceButton.onClick.RemoveListener(ChangePrice);
            if (settleButton) settleButton.onClick.RemoveListener(EndDay);
            bound = false;
        }

        private void AddMoney() { if (bridge.CanAct) economy.Money += addAmount; }
        private void ChangePrice()
        {
            if (bridge.CanAct) economy.ApplyPriceMultiplier(debugMultiplier);
        }
        private void EndDay() { bridge.RequestEndDay(); }
    }
}
