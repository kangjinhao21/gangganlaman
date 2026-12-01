using NUnit.Framework;
using TMPro;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;

public class WorkPanel : MonoBehaviour
{
    public const float maxTime = 5f;
    float costTime = maxTime;
    public TMP_Text text;
    public Slider slider;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }
    public void Work()
    {
        text.text = "打工中";
        costTime = maxTime;
    }
    // Update is called once per frame
    void Update()
    {
        if (costTime <= 0)
        {
            
            gameObject.SetActive(false);
        }
    }
    private void FixedUpdate()
    {
        slider.value = (maxTime-costTime)/maxTime;
        if ( costTime -(float)((int)costTime)  <= 0.001f) text.text += ".";
       // print(((float)((int)costTime)).ToString() + "  " + costTime.ToString());
        costTime -= 0.02f;
    }
}
