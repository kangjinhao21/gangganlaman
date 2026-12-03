using System.Collections;
using TMPro;
using UnityEngine;

namespace GH.Game.UI
{
    /// <summary>
    /// 进账反馈：钱变多时，数字持续抖动 + 金币音效 + 数字位置迸发金粒子。
    /// 只订阅 UINumberRoll 的数值变化事件，不参与任何经济计算。
    /// 钱变少（买入、还款）不触发。
    /// </summary>
    [DisallowMultipleComponent]
    public class UIMoneyGainFX : MonoBehaviour
    {
        [SerializeField] private UINumberRoll roll;
        [SerializeField] private TMP_Text label;

        [Header("开关")]
        [SerializeField] private bool doShake = true;
        [SerializeField] private bool doSound = true;
        [SerializeField] private bool doBurst = true;

        [Header("参数")]
        [SerializeField] private float shakeDuration = 0.5f;
        [SerializeField] private float shakeAmplitude = 7f;
        [SerializeField] private float shakeScale = 0.06f;
        [SerializeField] private int burstCount = 14;
        [SerializeField] private float burstSpread = 120f;
        [SerializeField] private Color burstTint = new Color(1f, 0.83f, 0.42f, 1f);
        [SerializeField] private float soundVolume = 0.5f;

        private RectTransform rt;
        private Vector2 basePosition;
        private bool canMove;
        private Coroutine shakeRoutine;

        private void Awake()
        {
            rt = transform as RectTransform;
            if (rt != null)
            {
                basePosition = rt.anchoredPosition;
                canMove = rt.parent == null || rt.parent.GetComponent<UnityEngine.UI.LayoutGroup>() == null;
            }

            if (roll == null) roll = GetComponent<UINumberRoll>();
            if (label == null) label = GetComponent<TMP_Text>();

            if (roll != null) roll.ValueChanged += OnValueChanged;
        }

        private void OnDestroy()
        {
            if (roll != null) roll.ValueChanged -= OnValueChanged;
        }

        private void OnValueChanged(double from, double to)
        {
            if (to <= from) return;
            Trigger();
        }

        /// <summary>也可以从外部手动调用（例如结算演出）。</summary>
        public void Trigger()
        {
            if (doSound) CoinSfx.Play(soundVolume);
            if (doBurst && rt != null) UIFxBurst.Spawn(rt, burstCount, burstSpread, burstTint);
            if (doShake && rt != null && doShake && isActiveAndEnabled)
            {
                if (shakeRoutine != null) StopCoroutine(shakeRoutine);
                shakeRoutine = StartCoroutine(ShakeRoutine());
            }
        }

        private IEnumerator ShakeRoutine()
        {
            float t = 0f;
            Vector3 baseScale = rt.localScale;

            while (t < shakeDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / shakeDuration);
                float damp = 1f - k;                 // 线性衰减
                damp *= damp;                        // 收尾更干脆

                if (canMove)
                {
                    Vector2 offset = Random.insideUnitCircle * (shakeAmplitude * damp);
                    rt.anchoredPosition = basePosition + offset;
                }
                rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-2.2f, 2.2f) * damp * 6f);

                float s = 1f + shakeScale * damp * (0.6f + 0.4f * Mathf.Sin(t * 60f));
                rt.localScale = baseScale * s;

                yield return null;
            }

            if (canMove) rt.anchoredPosition = basePosition;
            rt.localRotation = Quaternion.identity;
            rt.localScale = baseScale;
            shakeRoutine = null;
        }

        private void OnDisable()
        {
            if (shakeRoutine != null) { StopCoroutine(shakeRoutine); shakeRoutine = null; }
            if (rt != null)
            {
                if (canMove) rt.anchoredPosition = basePosition;
                rt.localRotation = Quaternion.identity;
            }
        }
    }
}
