using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// B 的打工演出面板，只负责播动画，不扣时间也不发工资。
/// 演出顺序：随机选一套（咖啡店/花店）→ 随机动作 → 左转一个随机角度停一下
/// → 右转一个随机角度停一下 → 摆正 → 用卡牌那种翻转动画切到下一个动作 → 循环到结束。
/// 结算由 WorkView 在演出结束时发起。
/// </summary>
public class WorkPanel : MonoBehaviour
{
    [Header("面板")]
    public TMP_Text text;
    public Slider slider;

    [Header("小人")]
    [SerializeField] private Image illust;
    [SerializeField] private Sprite[] cafeFrames = new Sprite[3];
    [SerializeField] private Sprite[] flowerFrames = new Sprite[3];

    [Header("时长")]
    [SerializeField] private float workDuration = 3f;

    [Header("翻转（切动作）")]
    [SerializeField] private float flipHalfDuration = 0.09f;
    [SerializeField] private float flipHold = 0.1f;

    [Header("摇摆")]
    [SerializeField] private float minAngle = 6f;
    [SerializeField] private float maxAngle = 13f;
    [SerializeField] private float rotateDuration = 0.26f;
    [SerializeField] private float holdMin = 0.12f;
    [SerializeField] private float holdMax = 0.28f;
    [SerializeField] private float settleAngle = 0f;

    public bool IsWorking { get; private set; }

    /// <summary>演出结束（包括被打断）时触发。</summary>
    public event Action Closed;

    private RectTransform illustRt;
    private Vector3 illustBaseScale;
    private Coroutine routine;
    private Action onFinished;
    private float elapsed;

    private void Awake()
    {
        if (illust != null && illustRt == null)
        {
            illustRt = (RectTransform)illust.transform;
            illustBaseScale = illustRt.localScale;
        }
    }

    /// <summary>开始一次打工演出，演出结束时回调 onFinished。</summary>
    public void Play(Action onFinished = null)
    {
        this.onFinished = onFinished;
        IsWorking = true;
        elapsed = 0f;

        if (text != null) text.text = "打工中";
        if (slider != null) slider.value = 0f;

        EnsureIllust();
        if (illust != null) illust.gameObject.SetActive(true);

        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(WorkRoutine());
    }

    private void EnsureIllust()
    {
        if (illust == null) return;
        if (illustRt == null)
        {
            illustRt = (RectTransform)illust.transform;
            illustBaseScale = illustRt.localScale;
        }
    }

    private Sprite[] PickSet()
    {
        bool hasCafe = cafeFrames != null && cafeFrames.Length > 0;
        bool hasFlower = flowerFrames != null && flowerFrames.Length > 0;
        if (hasCafe && hasFlower) return UnityEngine.Random.value < 0.5f ? cafeFrames : flowerFrames;
        if (hasCafe) return cafeFrames;
        if (hasFlower) return flowerFrames;
        return null;
    }

    private IEnumerator WorkRoutine()
    {
        Sprite[] set = PickSet();
        int index = set != null ? UnityEngine.Random.Range(0, set.Length) : -1;

        // 出场先翻一张
        if (set != null)
        {
            yield return FlipTo(set[index], v => elapsed += v);
            index = (index + 1) % set.Length;
        }

        while (elapsed < workDuration)
        {
            // 左转一个随机角度，停一下
            float left = UnityEngine.Random.Range(minAngle, maxAngle);
            yield return RotateTo(left, v => elapsed += v);
            if (elapsed >= workDuration) break;
            yield return Wait(UnityEngine.Random.Range(holdMin, holdMax), v => elapsed += v);

            // 右转一个随机角度，停一下
            float right = UnityEngine.Random.Range(minAngle, maxAngle);
            if (elapsed >= workDuration) break;
            yield return RotateTo(-right, v => elapsed += v);
            if (elapsed >= workDuration) break;
            yield return Wait(UnityEngine.Random.Range(holdMin, holdMax), v => elapsed += v);

            // 摆正
            if (elapsed >= workDuration) break;
            yield return RotateTo(settleAngle, v => elapsed += v);

            // 翻转切动作
            if (elapsed >= workDuration) break;
            if (set != null)
            {
                yield return FlipTo(set[index], v => elapsed += v);
                index = (index + 1) % set.Length;
            }
        }

        Finish();
    }

    private IEnumerator RotateTo(float targetAngle, Action<float> tick)
    {
        EnsureIllust();
        if (illustRt == null)
        {
            tick?.Invoke(0.05f);
            yield break;
        }

        float from = illustRt.localEulerAngles.z;
        if (from > 180f) from -= 360f;
        float t = 0f;
        while (t < rotateDuration)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            tick?.Invoke(dt);
            float k = Mathf.Clamp01(t / rotateDuration);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            float angle = Mathf.Lerp(from, targetAngle, ease);
            illustRt.localEulerAngles = new Vector3(0f, 0f, angle);
            UpdateSlider();
            yield return null;
        }
        illustRt.localEulerAngles = new Vector3(0f, 0f, targetAngle);
    }

    private IEnumerator Wait(float seconds, Action<float> tick)
    {
        float t = 0f;
        while (t < seconds)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            tick?.Invoke(dt);
            UpdateSlider();
            yield return null;
        }
    }

    /// <summary>把 X 轴缩到 0 换图再展开，和 CardFaceFlip 的翻转同原理。</summary>
    private IEnumerator FlipTo(Sprite next, Action<float> tick)
    {
        EnsureIllust();
        if (illustRt == null || illust == null)
        {
            tick?.Invoke(flipHalfDuration * 2f);
            yield break;
        }

        Vector3 baseScale = illustBaseScale == Vector3.zero ? Vector3.one : illustBaseScale;

        float t = 0f;
        while (t < flipHalfDuration)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            tick?.Invoke(dt);
            float k = Mathf.Clamp01(t / flipHalfDuration);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            illustRt.localScale = new Vector3(Mathf.Lerp(baseScale.x, 0f, ease), baseScale.y, baseScale.z);
            UpdateSlider();
            yield return null;
        }

        illustRt.localScale = new Vector3(0f, baseScale.y, baseScale.z);
        if (next != null) illust.sprite = next;

        t = 0f;
        while (t < flipHalfDuration)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            tick?.Invoke(dt);
            float k = Mathf.Clamp01(t / flipHalfDuration);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            illustRt.localScale = new Vector3(Mathf.Lerp(0f, baseScale.x, ease), baseScale.y, baseScale.z);
            UpdateSlider();
            yield return null;
        }

        illustRt.localScale = baseScale;
        yield return Wait(flipHold, tick);
    }

    private void UpdateSlider()
    {
        if (slider == null) return;
        // 进度由 WorkRoutine 内部累计，这里只做平滑显示
        slider.value = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, workDuration));
    }

    private void Finish()
    {
        if (!IsWorking) return;
        IsWorking = false;
        routine = null;

        if (illustRt != null)
        {
            illustRt.localEulerAngles = Vector3.zero;
            illustRt.localScale = illustBaseScale == Vector3.zero ? Vector3.one : illustBaseScale;
        }
        if (illust != null) illust.gameObject.SetActive(false);
        if (slider != null) slider.value = 1f;

        var done = onFinished;
        onFinished = null;
        done?.Invoke();

        gameObject.SetActive(false);
        Closed?.Invoke();
    }

    private void OnDisable()
    {
        if (!IsWorking) return;
        IsWorking = false;
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        onFinished = null;
        if (illust != null) illust.gameObject.SetActive(false);
        Closed?.Invoke();
    }
}
