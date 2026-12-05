using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace GH.Game.UI
{
    /// <summary>
    /// Purely visual helper: shows the card back while hidden and plays a short
    /// Y-axis flip to the card face once the card is clicked (revealed).
    /// It never touches game logic, state or data - it only swaps sprites,
    /// animates localScale and recolours the label.
    /// </summary>
    [RequireComponent(typeof(Button))]
    [DisallowMultipleComponent]
    public class CardFaceFlip : MonoBehaviour
    {
        [SerializeField] private Image faceImage;
        [SerializeField] private TMPro.TMP_Text label;

        [SerializeField] private Sprite backSprite;
        [SerializeField] private Sprite frontSprite;

        [SerializeField] private Color backInk = new Color(0.878f, 0.745f, 0.451f, 1f);  // #E0BE73
        [SerializeField] private Color frontInk = new Color(0.251f, 0.153f, 0.059f, 1f); // #40270F

        [Header("Flip")]
        [SerializeField] private float halfDuration = 0.11f;
        [SerializeField] private float popScale = 1.06f;

        private RectTransform rt;
        private bool revealed;
        private bool animating;

        /// <summary>这张牌是否已经被翻开（供发牌动画等表现层判断，不做业务用途）。</summary>
        public bool IsRevealed => revealed;

        /// <summary>翻转动画是否正在播（悬停缩放要避让，别和它抢 localScale）。</summary>
        public bool IsAnimating => animating;

        private void Awake()
        {
            rt = (RectTransform)transform;
            if (faceImage == null) faceImage = GetComponent<Image>();
            if (label == null) label = GetComponentInChildren<TMPro.TMP_Text>();

            if (label != null)
            {
                // 数值始终单行显示，放不下时自动缩小字号
                label.enableAutoSizing = true;
                label.fontSizeMin = 8f;
                label.fontSizeMax = 34f;
                label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                label.overflowMode = TMPro.TextOverflowModes.Overflow;
                label.alignment = TMPro.TextAlignmentOptions.Center;
            }

            ApplyFace(false);
            // 注意：这里不再自己监听 Button.onClick。
            // 翻牌是"业务提交成功后"才允许播的表现，由 CardBoardController 调 RevealAfterCommit()。
            // （A/B 共享脚本的最小补丁，见 A_剩余任务_配套参考代码 SharedPatch/CardFaceFlip.patch）
        }

        /// <summary>
        /// 只有翻牌业务真正成功（扣时、算涨跌、发事件都过了）才调用这个方法播翻面。
        /// 业务被拦下时牌面保持牌背，不会出现"没扣时间却翻开了"。
        /// </summary>
        public void RevealAfterCommit()
        {
            Reveal();
        }

        /// <summary>
        /// 读档只恢复正反面，不播动画、不触发收益、不再扣时间。
        /// </summary>
        public void RestoreFace(bool value)
        {
            StopAllCoroutines();
            revealed = value;
            animating = false;

            if (rt == null) rt = (RectTransform)transform;
            Vector3 scale = rt.localScale;
            // 翻到一半（x≈0）的场景不能留着，至少还原成正面的宽度
            float width = Mathf.Abs(scale.x) < 0.001f ? 1f : Mathf.Abs(scale.x);
            rt.localScale = new Vector3(width, scale.y, scale.z);

            ApplyFace(value);
        }

        private void Update()
        {
            // 牌背不显示任何文字：占位符 "?" 由 CardBoardController 在建牌时写入，
            // 这里每帧清一次，直到这张牌被翻开为止（只在有文字时才操作，开销可忽略）。
            if (!revealed && label != null && label.text.Length > 0)
            {
                label.text = string.Empty;
            }
        }

        private void Reveal()
        {
            if (revealed || animating) return;
            revealed = true;
            StartCoroutine(FlipRoutine());
        }

        private IEnumerator FlipRoutine()
        {
            animating = true;

            Vector3 startScale = rt.localScale;
            float baseX = Mathf.Approximately(startScale.x, 0f) ? 1f : Mathf.Abs(startScale.x);
            float sign = startScale.x < 0f ? -1f : 1f;

            // 第一半：从正面朝前转到侧立（x 缩到 0）
            float t = 0f;
            while (t < halfDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / halfDuration);
                float ease = 1f - Mathf.Pow(1f - k, 3f);           // ease-out
                float sx = Mathf.Lerp(baseX, 0f, ease);
                float sy = Mathf.Lerp(startScale.y, startScale.y * popScale, ease);
                rt.localScale = new Vector3(sx * sign, sy, startScale.z);
                yield return null;
            }
            rt.localScale = new Vector3(0f, startScale.y * popScale, startScale.z);

            // 侧立时换面，并让数值就位
            ApplyFace(true);

            // 第二半：从侧立转回正对镜头
            t = 0f;
            while (t < halfDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / halfDuration);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                float sx = Mathf.Lerp(0f, baseX, ease);
                float sy = Mathf.Lerp(startScale.y * popScale, startScale.y, ease);
                rt.localScale = new Vector3(sx * sign, sy, startScale.z);
                yield return null;
            }

            rt.localScale = new Vector3(baseX * sign, startScale.y, startScale.z);
            animating = false;
        }

        private void ApplyFace(bool face)
        {
            if (faceImage != null)
            {
                var s = face ? frontSprite : backSprite;
                if (s != null) faceImage.sprite = s;
            }
            if (label != null) label.color = face ? frontInk : backInk;
        }
    }
}
