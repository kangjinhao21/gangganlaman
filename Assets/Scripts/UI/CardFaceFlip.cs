using UnityEngine;
using UnityEngine.UI;

namespace GH.Game.UI
{
    /// <summary>
    /// Purely visual helper: shows the card back while hidden, and the card face
    /// once the card has been clicked (revealed). Does not touch any game logic,
    /// state or data - it only swaps sprites and the label colour.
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

        private bool revealed;

        private void Awake()
        {
            if (faceImage == null) faceImage = GetComponent<Image>();
            if (label == null) label = GetComponentInChildren<TMPro.TMP_Text>();

            Apply(false);
            GetComponent<Button>().onClick.AddListener(Reveal);
        }

        private void Reveal()
        {
            if (revealed) return;
            revealed = true;
            Apply(true);
        }

        private void Apply(bool face)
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
