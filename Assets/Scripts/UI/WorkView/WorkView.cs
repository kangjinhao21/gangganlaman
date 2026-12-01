using Unity.AppUI.UI;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;

public class WorkView : MonoBehaviour
{
    public Button workButton;
    public GameObject workPanel;
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        workButton.onClick.AddListener(OnWorkButtonClicked);
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    void OnWorkButtonClicked()
    {
        if (WorkController.Instance.Work())
        {
            workPanel.SetActive(true);
            workPanel.GetComponent<WorkPanel>().Work();
        }

        
 
    }
}
