using UnityEngine;
using UnityEngine.UI;

namespace GH.Game.UI
{
    /// <summary>
    /// 纯表现层兜底：数据里没有图标（ItemData.icon == null）时，
    /// Image.sprite 为 null 会被 uGUI 画成一个纯白方块，很难看。
    /// 这里在每帧末尾把空图标补成一个空槽底图，有图标时完全不干预。
    /// </summary>
    [DisallowMultipleComponent]
    public class UIIconFallback : MonoBehaviour
    {
        [SerializeField] private Image target;
        [SerializeField] private Sprite emptySprite;
        [SerializeField] private Color emptyTint = new Color(0.36f, 0.42f, 0.36f, 0.55f);

        private void Awake()
        {
            if (target == null) target = GetComponent<Image>();
        }

        private void LateUpdate()
        {
            if (target == null) return;

            bool empty = target.sprite == null;
            if (empty)
            {
                if (emptySprite != null) target.sprite = emptySprite;
                target.color = emptyTint;
            }
            else
            {
                target.color = Color.white;
            }
        }
    }
}
