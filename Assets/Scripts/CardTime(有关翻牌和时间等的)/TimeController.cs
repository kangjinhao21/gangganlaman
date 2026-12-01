using System;
using UnityEngine;

public class TimeController : MonoBehaviour
{
    // 每天的初始时间，可在 Unity Inspector 中修改
    [Header("Test Settings")]
    [SerializeField] private int startingDayTime = 6;
    public static TimeController Instance{
        get;
        set;
    } 
    // 当前剩余时间
    public int Remaining { get; private set; }

    // 当天的总时间
    public int DailyMax { get; private set; }

    // 时间变化事件，用于通知 UI 更新
    public event Action<int> TimeChanged;
    public event Action<int> TimeSpent; // 成功扣时后，把实际扣掉的格数传给事件系统。
    public event Action DayStarted; // 新一天的时间重置后，通知各系统换日。

    // 游戏对象初始化时执行
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        if (Instance == null) Instance = this;
        // 确保每天至少有 1 格时间
        DailyMax = Mathf.Max(1, startingDayTime);
        Remaining = DailyMax;
    }

    // 尝试消耗指定数量的时间
    public bool TrySpend(int cost)
    {
        // 消耗值无效或时间不足时，拒绝操作
        if (cost <= 0 || Remaining < cost) return false;

        // 扣除时间
        Remaining -= cost;

        // 通知其他系统时间已改变
        TimeChanged?.Invoke(Remaining);
        TimeSpent?.Invoke(cost);
        return true;
    }

    // 主动结束当天：清空余时，让时间文字和进度条同步刷新。
    public void ClearRemainingForDayEnd()
    {
        if (Remaining == 0) return;
        Remaining = 0;
        TimeChanged?.Invoke(Remaining);
    }

    // 进入新的一天时重置时间
    public void ResetDay(int maxTime)
    {
        // 更新每日总时间，并恢复剩余时间
        DailyMax = Mathf.Max(1, maxTime);
        Remaining = DailyMax;
        DayStarted?.Invoke();

        // 通知 UI 刷新时间显示
        TimeChanged?.Invoke(Remaining);
    }

    // 道具等外部来源增加时间（不会触发“新的一天”）
    public void GainTime(int amount)
    {
        if (amount <= 0) return;
        Remaining = Mathf.Min(DailyMax, Remaining + amount);
        TimeChanged?.Invoke(Remaining);
    }}