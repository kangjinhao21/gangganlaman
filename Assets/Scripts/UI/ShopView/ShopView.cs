using Unity.AppUI.UI;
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
        if (TimeController.Instance.TrySpend(1))
        {

            shopPanel.SetActive(true);
            shopPanel.GetComponent<ShopPanel>().UpdateSelf();
            shopPanel.GetComponent<ShopPanel>().Init();
        }
    }
}
