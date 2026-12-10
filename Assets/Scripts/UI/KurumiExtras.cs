using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 运行时补齐几个「场景里没摆、但功能需要」的按钮，并做信用点数值同步。
    /// 放在一个隐藏的常驻对象上，场景加载后自动接管。
    /// </summary>
    public class KurumiExtras : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindAnyObjectByType<KurumiExtras>() != null) return;
            var go = new GameObject("KurumiExtras");
            DontDestroyOnLoad(go);
            go.AddComponent<KurumiExtras>();
        }

        ShopPanel shop;
        CardBoardController board;

        readonly List<TMP_Text> moneyLabels = new List<TMP_Text>();
        readonly List<Image> badges = new List<Image>();
        readonly List<TMP_Text> badgeCounts = new List<TMP_Text>();
        CardBoardController badgeOwner;

        void Update()
        {
            TryInstallMarkBadges();
        }

        // ---------------- 牌面印记角标 ----------------
        static readonly string[] BadgeSpriteNames = { "up", "down", "triangle", "square", "star", "dollar" };

        static Sprite BadgeSprite(int kindIndex)
        {
            if (kindIndex < 0 || kindIndex >= BadgeSpriteNames.Length) return null;
            return Resources.Load<Sprite>("MarkBadges/" + BadgeSpriteNames[kindIndex]);
        }

        void TryInstallMarkBadges()
        {
            if (board == null) board = FindAnyObjectByType<CardBoardController>(FindObjectsInactive.Include);
            if (board == null) return;

            var field = typeof(CardBoardController).GetField("buttons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var list = field?.GetValue(board) as IList<Button>;
            if (list == null || list.Count == 0) return;

            bool stale = badgeOwner != board || badges.Count != list.Count;
            if (!stale)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (badges[i] == null || list[i] == null || badges[i].transform.parent != list[i].transform)
                    {
                        stale = true;
                        break;
                    }
                }
            }
            if (stale)
            {
                badges.Clear();
                badgeCounts.Clear();
                for (int i = 0; i < list.Count; i++)
                {
                    var card = list[i];
                    if (card == null) { badges.Add(null); badgeCounts.Add(null); continue; }

                    var existing = card.transform.Find("印记角标");
                    Image img;
                    TMP_Text count;
                    if (existing != null)
                    {
                        img = existing.GetComponent<Image>();
                        count = existing.Find("数量")?.GetComponent<TMP_Text>();
                    }
                    else
                    {
                        var go = new GameObject("印记角标", typeof(RectTransform));
                        go.transform.SetParent(card.transform, false);
                        img = go.AddComponent<Image>();
                        img.raycastTarget = false;
                        img.preserveAspect = true;

                        var rt = img.rectTransform;
                        rt.anchorMin = new Vector2(0f, 1f);
                        rt.anchorMax = new Vector2(0f, 1f);
                        rt.pivot = new Vector2(0f, 1f);
                        rt.anchoredPosition = new Vector2(6f, -6f);
                        rt.sizeDelta = new Vector2(34f, 34f);

                        var countGo = new GameObject("数量", typeof(RectTransform));
                        countGo.transform.SetParent(go.transform, false);
                        count = countGo.AddComponent<TextMeshProUGUI>();
                        count.font = UiKit.Font;
                        count.fontSize = 18f;
                        count.enableAutoSizing = false;
                        count.textWrappingMode = TextWrappingModes.NoWrap;
                        count.alignment = TextAlignmentOptions.BottomRight;
                        count.color = new Color32(0xE0, 0xE0, 0xD5, 0xFF);
                        count.raycastTarget = false;
                        var crt = count.rectTransform;
                        crt.anchorMin = new Vector2(0f, 0f);
                        crt.anchorMax = new Vector2(1f, 1f);
                        crt.offsetMin = new Vector2(-6f, -2f);
                        crt.offsetMax = new Vector2(10f, 10f);
                    }
                    badges.Add(img);
                    badgeCounts.Add(count);
                }
                badgeOwner = board;
            }

            for (int i = 0; i < badges.Count; i++)
            {
                if (badges[i] == null) continue;

                bool has = Kurumi.Core.CardMarks.Has(i);
                int count = has ? Kurumi.Core.CardMarks.Count(i) : 0;
                Sprite sprite = null;
                if (has)
                {
                    var kinds = Kurumi.Core.CardMarks.Get(i);
                    if (kinds != null && kinds.Count > 0) sprite = BadgeSprite((int)kinds[0]);
                }
                if (badges[i].sprite != sprite) badges[i].sprite = sprite;

                var countText = badgeCounts[i];
                if (countText != null)
                {
                    string label = count > 1 ? "x" + count : "";
                    if (countText.text != label) countText.text = label;
                }

                var card = list[i];
                bool revealed = false;
                if (card != null)
                {
                    var flip = card.GetComponent<GH.Game.UI.CardFaceFlip>();
                    if (flip != null) revealed = flip.IsRevealed;
                }
                bool show = !revealed && sprite != null;
                if (badges[i].gameObject.activeSelf != show) badges[i].gameObject.SetActive(show);
            }
        }
    }
}
