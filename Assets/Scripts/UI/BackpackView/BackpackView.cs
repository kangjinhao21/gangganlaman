using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;

public class BackpackView : MonoBehaviour
{
    public Button OpenBackpack;
    public GameObject backpackPanel;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        OpenBackpack.onClick.AddListener(OnOpenBackpack);
    }

    // Update is called once per frame

    void OnOpenBackpack()
    {
        // 商店 / 打工 / A 的窗口开着时不允许再叠背包
        if (!BPanelGuard.CanOpenPanel(out string reason))
        {
            Debug.Log("[BackpackView] 打不开背包：" + reason);
            return;
        }

        backpackPanel.SetActive(true);
        backpackPanel.GetComponent<BackpackPanel>().UpdateSelf();
    }
}
