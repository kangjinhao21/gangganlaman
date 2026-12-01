using Unity.AppUI.UI;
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
        backpackPanel.SetActive(true);
        backpackPanel.GetComponent<BackpackPanel>().UpdateSelf();
    }
}
