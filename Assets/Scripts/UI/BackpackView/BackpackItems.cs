using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>背包里的一个格子（纯显示用），数据由 BackpackPanel 从 BackpackItemData 灌进来。</summary>
public class BackpackItems : MonoBehaviour
{
    public Image itemTexture;
    public ItemData itemData;
    public Button itemButton;
    public TMP_Text countText;
    public int count = 0;

    void Start()
    {
        if (itemButton != null)
            itemButton.onClick.AddListener(itemButtonClicked);
        // 不在这里 UpdateSelf：内容由 BackpackPanel 统一灌入，
        // 否则新创建的格子在 Start 时会把面板刚设好的数据清空。
    }

    public void UpdateSelf()
    {
        if (itemTexture != null)
            itemTexture.sprite = (itemData != null) ? itemData.icon : null;

        if (countText != null)
            countText.text = count > 1 ? count.ToString() : "";
    }

    void itemButtonClicked()
    {
        BackpackController.Instance.ClickItemButton(this);
    }
}
