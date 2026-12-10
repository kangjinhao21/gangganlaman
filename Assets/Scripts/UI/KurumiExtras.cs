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
        readonly List<TMP_Text> badges = new List<TMP_Text>();
        CardBoardController badgeOwner;

        void Update()
        {
            TryInstallMarkBadges();
        }

        // ---------------- 牌面印记角标 ----------------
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
                for (int i = 0; i < list.Count; i++)
                {
                    var card = list[i];
                    if (card == null) { badges.Add(null); continue; }

                    var existing = card.transform.Find("印记角标");
                    TMP_Text tmp;
                    if (existing != null)
                    {
                        tmp = existing.GetComponent<TMP_Text>();
                    }
                    else
                    {
                        var go = new GameObject("印记角标", typeof(RectTransform));
                        go.transform.SetParent(card.transform, false);
                        tmp = go.AddComponent<TextMeshProUGUI>();
                        tmp.font = UiKit.Font;
                        tmp.fontSize = 30f;
                        tmp.enableAutoSizing = true;
                        tmp.fontSizeMin = 8f;
                        tmp.fontSizeMax = 30f;
                        tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                        tmp.overflowMode = TextOverflowModes.Overflow;
                        tmp.alignment = TextAlignmentOptions.TopLeft;
                        tmp.color = new Color32(0xE0, 0xE0, 0xD5, 0xFF);
                        tmp.raycastTarget = false;

                        // 锚到父牌上、留 6px 边距，角标永远不超出牌面
                        var rt = tmp.rectTransform;
                        rt.anchorMin = new Vector2(0f, 0f);
                        rt.anchorMax = new Vector2(1f, 1f);
                        rt.pivot = new Vector2(0.5f, 0.5f);
                        rt.offsetMin = new Vector2(6f, 6f);
                        rt.offsetMax = new Vector2(-6f, -6f);
                    }
                    badges.Add(tmp);
                }
                badgeOwner = board;
            }

            for (int i = 0; i < badges.Count; i++)
            {
                if (badges[i] == null) continue;
                string text = Kurumi.Core.CardMarks.Has(i) ? Kurumi.Core.CardMarks.Describe(i) : "";
                if (badges[i].text != text) badges[i].text = text;

                // 只在牌背显示：翻牌之后牌面显示涨跌幅，不再压印记
                var card = list[i];
                bool revealed = false;
                if (card != null)
                {
                    var flip = card.GetComponent<GH.Game.UI.CardFaceFlip>();
                    if (flip != null) revealed = flip.IsRevealed;
                }
                bool show = !revealed && !string.IsNullOrEmpty(text);
                if (badges[i].gameObject.activeSelf != show) badges[i].gameObject.SetActive(show);
            }
        }
    }
}
