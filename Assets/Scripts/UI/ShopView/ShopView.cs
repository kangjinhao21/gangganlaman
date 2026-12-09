using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
public class ShopView : MonoBehaviour
{
    public Button shopButton;
    public GameObject shopPanel;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        shopButton.onClick.AddListener(OnShopButtonClicked);
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    void OnShopButtonClicked()
    {
        // A 的窗口或别的 B 面板已经开着时不允许再叠一层
        if (!BPanelGuard.CanOpenPanel(out string reason))
        {
            Debug.Log("[ShopView] 打不开商店：" + reason);
            return;
        }

        // ALL IN 模式：商店不扣时间（只有翻牌和打工扣）
        if (Kurumi.Core.GameMode.IsAllIn || TimeController.Instance.TrySpend(1))
        {

            shopPanel.SetActive(true);
            shopPanel.GetComponent<ShopPanel>().UpdateSelf();
            shopPanel.GetComponent<ShopPanel>().Init();
        }
    }
}
