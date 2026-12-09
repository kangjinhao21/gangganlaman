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

        // 进商店固定消耗 1 格时间（ALL IN 模式同样扣）
        if (TimeController.Instance.TrySpend(1))
        {

            shopPanel.SetActive(true);
            shopPanel.GetComponent<ShopPanel>().UpdateSelf();
            shopPanel.GetComponent<ShopPanel>().Init();
        }
    }
}
