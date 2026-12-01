using TMPro;
using Unity.AppUI.UI;
using UnityEngine;
using UnityEngine.UI;
//using UnityEngine.UIElements;
using Button = UnityEngine.UI.Button;
public class ShopItems : MonoBehaviour
{
    public Image itemTexture;
    public ItemData itemData;
    public Button itemButton;
    public TMP_Text countText;

    public void Start()
    {
        itemButton.onClick.AddListener(itemButtonClicked);
        ShopController.Instance.OnUpdateItemButton += UpdateSelf;
        UpdateSelf();
    

    }

    public void UpdateSelf()
    {
       // print(itemTexture);
        if (itemData != null && itemData.icon != null) itemTexture.sprite = itemData.icon;
        else itemTexture.sprite = null;

    }
   
    //void 
    void itemButtonClicked()
    {
        //print("我被点了QAQ");
        //print(itemData);
        UpdateSelf();
        ShopController.Instance.UpdateItemDes(this);
    }

}
