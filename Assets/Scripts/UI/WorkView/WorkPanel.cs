using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>B 的打工进度面板，仅显示进度，不再次扣时或发工资。</summary>
public class WorkPanel : MonoBehaviour
{
    public const float maxTime = 5f;
    private float costTime;
    public TMP_Text text;
    public Slider slider;
    public bool IsWorking { get; private set; }
    public event Action Closed;
    public void Work()
    {
        costTime = maxTime;
        IsWorking = true;
        text.text = "打工中";
        slider.value = 0f;
    }
    private void Update()
    {
        if (!IsWorking) return;
        costTime = Mathf.Max(0f, costTime - Time.unscaledDeltaTime);
        slider.value = 1f - costTime / maxTime;
        if (costTime <= 0f) gameObject.SetActive(false);
    }
    private void OnDisable()
    {
        IsWorking = false;
        Closed?.Invoke();
    }
}
