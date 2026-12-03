using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace GH.Game.UI
{
    /// <summary>
    /// 数字滚动：文本里包含数字时，变化会从旧值平滑推到新值。
    /// 文本前后缀（例如 "¥"、"余额："、"%") 原样保留；动画结束后写回原始字符串，
    /// 保证显示与业务逻辑给出的文案完全一致。
    /// </summary>
    [DisallowMultipleComponent]
    public class UINumberRoll : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private float duration = 0.45f;
        [SerializeField] private float minDelta = 0.001f;

        /// <summary>数值真的发生滚动时触发：(旧显示值, 新目标值)。纯表现层用来做震动/音效/粒子。</summary>
        public event System.Action<double, double> ValueChanged;

        private static readonly Regex NumberPattern =
            new Regex(@"[-+]?\d+(?:[.,]\d+)?", RegexOptions.Compiled);

        private string lastExternal = string.Empty;
        private double shownValue;
        private bool hasValue;
        private Coroutine routine;
        private bool writing;

        private void Awake()
        {
            if (label == null) label = GetComponent<TMP_Text>();
            if (label != null) lastExternal = label.text;
        }

        private void LateUpdate()
        {
            if (label == null || writing) return;
            if (label.text == lastExternal) return;

            string incoming = label.text;
            lastExternal = incoming;

            if (!TryParse(incoming, out double target, out string prefix, out string suffix, out int decimals))
            {
                hasValue = false;
                return;
            }

            if (!hasValue || Mathf.Abs((float)(target - shownValue)) < minDelta)
            {
                shownValue = target;
                hasValue = true;
                return;
            }

            if (routine != null) StopCoroutine(routine);
            if (!isActiveAndEnabled) { shownValue = target; return; }
            ValueChanged?.Invoke(shownValue, target);
            routine = StartCoroutine(Roll(shownValue, target, prefix, suffix, decimals, incoming));
        }

        private static bool TryParse(string text, out double value, out string prefix, out string suffix, out int decimals)
        {
            value = 0; prefix = string.Empty; suffix = string.Empty; decimals = 0;
            if (string.IsNullOrEmpty(text)) return false;

            var match = NumberPattern.Match(text);
            if (!match.Success) return false;

            string raw = match.Value.Replace(",", string.Empty);
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;

            prefix = text.Substring(0, match.Index);
            suffix = text.Substring(match.Index + match.Length);

            int dot = raw.IndexOf('.');
            decimals = dot >= 0 ? raw.Length - dot - 1 : 0;
            if (decimals > 4) decimals = 4;
            return true;
        }

        private IEnumerator Roll(double from, double to, string prefix, string suffix, int decimals, string finalText)
        {
            writing = true;
            float t = 0f;
            string fmt = decimals > 0 ? "F" + decimals : "F0";

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                double v = from + (to - from) * ease;
                shownValue = v;

                if (label != null)
                {
                    label.text = prefix + v.ToString(fmt, CultureInfo.InvariantCulture) + suffix;
                    lastExternal = label.text;
                }
                yield return null;
            }

            if (label != null)
            {
                label.text = finalText;
                lastExternal = finalText;
            }
            shownValue = to;
            writing = false;
            routine = null;
        }
    }
}
