using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kurumi.Core;

namespace Kurumi.UI
{
    public class KurumiExtras : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<KurumiExtras>() != null)
                return;

            var go = new GameObject("KurumiExtras");

            DontDestroyOnLoad(go);

            go.AddComponent<KurumiExtras>();
        }

        private CardBoardController board;

        // 每张卡牌对应的两个印记显示位置。
        private class BadgePair
        {
            public Button owner;
            public Image first;
            public Image second;
            public TMP_Text count;
        }

        private readonly List<BadgePair> badges =
            new List<BadgePair>();

        private readonly Dictionary<CardMark, Sprite> sprites =
            new Dictionary<CardMark, Sprite>();

        private void Awake()
        {
            LoadSprites();
        }

        // 按照实际印记类型绑定图片。
        private void LoadSprites()
        {
            sprites[CardMark.Triangle] =
                Resources.Load<Sprite>("MarkBadges/triangle");

            sprites[CardMark.Dollar] =
                Resources.Load<Sprite>("MarkBadges/dollar");

            sprites[CardMark.Square] =
                Resources.Load<Sprite>("MarkBadges/square");

            sprites[CardMark.Star] =
                Resources.Load<Sprite>("MarkBadges/star");

            sprites[CardMark.Up] =
                Resources.Load<Sprite>("MarkBadges/up");

            sprites[CardMark.Down] =
                Resources.Load<Sprite>("MarkBadges/down");
        }

        private Sprite GetSprite(CardMark kind)
        {
            return sprites.TryGetValue(kind, out var sprite)
                ? sprite
                : null;
        }

        private void LateUpdate()
        {
            if (board == null)
            {
                badges.Clear();

                board =
                    FindAnyObjectByType<CardBoardController>();
            }

            if (board == null)
                return;

            var cards = board.MarkBadgeButtons;

            if (cards == null)
                return;

            SyncBadges(cards);

            for (int i = 0; i < badges.Count; i++)
            {
                RefreshBadge(i);
            }
        }

        // 换日、读档或重新生成牌阵后重新建立图标。
        private void SyncBadges(IReadOnlyList<Button> cards)
        {
            bool rebuild = badges.Count != cards.Count;

            if (!rebuild)
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    if (badges[i] == null ||
                        badges[i].owner != cards[i] ||
                        badges[i].first == null ||
                        badges[i].second == null)
                    {
                        rebuild = true;
                        break;
                    }
                }
            }

            if (!rebuild)
                return;

            badges.Clear();

            foreach (var card in cards)
            {
                badges.Add(
                    card != null
                        ? CreateBadgePair(card)
                        : null);
            }
        }

        private BadgePair CreateBadgePair(Button card)
        {
            Image first = CreateImage(
                card.transform,
                "印记角标1",
                0.06f,
                0.32f);

            Image second = CreateImage(
                card.transform,
                "印记角标2",
                0.36f,
                0.62f);

            TMP_Text count = CreateCount(first.transform);

            first.gameObject.SetActive(false);
            second.gameObject.SetActive(false);

            return new BadgePair
            {
                owner = card,
                first = first,
                second = second,
                count = count
            };
        }

        // 使用相对锚点，适应不同大小的卡牌。
        private Image CreateImage(
            Transform parent,
            string objectName,
            float left,
            float right)
        {
            Transform existing = parent.Find(objectName);

            if (existing != null)
                return existing.GetComponent<Image>();

            var go = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(LayoutElement));

            go.transform.SetParent(parent, false);

            var layout = go.GetComponent<LayoutElement>();
            layout.ignoreLayout = true;

            var image = go.GetComponent<Image>();

            image.raycastTarget = false;
            image.preserveAspect = true;

            RectTransform rt = image.rectTransform;

            rt.anchorMin = new Vector2(left, 0.72f);
            rt.anchorMax = new Vector2(right, 0.94f);

            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return image;
        }

        private TMP_Text CreateCount(Transform parent)
        {
            Transform existing = parent.Find("数量");

            if (existing != null)
                return existing.GetComponent<TMP_Text>();

            var go = new GameObject(
                "数量",
                typeof(RectTransform));

            go.transform.SetParent(parent, false);

            var text = go.AddComponent<TextMeshProUGUI>();

            text.font = UiKit.Font;

            text.enableAutoSizing = true;
            text.fontSizeMin = 8f;
            text.fontSizeMax = 18f;

            text.alignment =
                TextAlignmentOptions.BottomRight;

            text.color =
                new Color32(0xE0, 0xE0, 0xD5, 0xFF);

            text.raycastTarget = false;

            RectTransform rt = text.rectTransform;

            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return text;
        }

        private void RefreshBadge(int index)
        {
            BadgePair pair = badges[index];

            if (pair == null)
                return;

            var kinds = CardMarks.Get(index);

            // 已翻开的卡牌不显示印记。
            if (!GameMode.IsAllIn ||
                board.IsCardRevealed(index) ||
                kinds == null ||
                kinds.Count == 0)
            {
                ShowImage(pair.first, null);
                ShowImage(pair.second, null);

                SetCount(pair.count, "");

                return;
            }

            ShowImage(
                pair.first,
                GetSprite(kinds[0]));

            if (kinds.Count == 1)
            {
                ShowImage(pair.second, null);
                SetCount(pair.count, "");

                return;
            }

            // 两个相同印记：一个图标加 x2。
            if (kinds[0] == kinds[1])
            {
                ShowImage(pair.second, null);
                SetCount(pair.count, "x2");
            }
            else
            {
                // 两个不同印记：分别显示。
                ShowImage(
                    pair.second,
                    GetSprite(kinds[1]));

                SetCount(pair.count, "");
            }
        }

        private static void ShowImage(
            Image image,
            Sprite sprite)
        {
            if (image == null)
                return;

            if (image.sprite != sprite)
                image.sprite = sprite;

            bool visible = sprite != null;

            if (image.gameObject.activeSelf != visible)
                image.gameObject.SetActive(visible);
        }

        private static void SetCount(
            TMP_Text text,
            string value)
        {
            if (text != null && text.text != value)
                text.text = value;
        }
    }
}