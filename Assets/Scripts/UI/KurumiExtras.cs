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
        BackpackPanel bag;
        CardBoardController board;

        readonly List<TMP_Text> moneyLabels = new List<TMP_Text>();
        readonly List<TMP_Text> badges = new List<TMP_Text>();
        CardBoardController badgeOwner;

        void Update()
        {
            TryInstallShop();
            TryInstallBackpack();
            TrySyncShopCredit();
            TryInstallMarkBadges();
        }

        // ---------------- 商店：刷新按钮 ----------------
        void TryInstallShop()
        {
            if (shop == null) shop = FindAnyObjectByType<ShopPanel>(FindObjectsInactive.Include);
            if (shop == null) return;
            if (!shop.gameObject.activeInHierarchy) return;
            if (shop.transform.Find("刷新商品按钮") != null) return;

            var btn = UiKit.Plate(shop.transform, "刷新商品按钮", "刷新商品", new Vector2(200f, 62f), Color.white, 22f);
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-140f, 96f);
            btn.onClick.AddListener(() =>
            {
                if (ShopController.Instance == null) return;
                if (ShopController.Instance.TryRefreshWithCredit()) shop.Init();
            });
        }

        // ---------------- 商店：信用点数字实时同步 ----------------
        void TrySyncShopCredit()
        {
            if (shop == null) return;
            if (!Kurumi.Economy.CreditEconomy.Enabled) return;

            if (moneyLabels.Count == 0)
            {
                foreach (var t in shop.GetComponentsInChildren<TMP_Text>(true))
                    moneyLabels.Add(t);
            }

            string text = "信用点  " + Kurumi.Economy.CreditEconomy.Credits;
            if (shop.money != null) shop.money.text = text;
        }

        // ---------------- 背包：出售按钮 ----------------
        void TryInstallBackpack()
        {
            if (bag == null) bag = FindAnyObjectByType<BackpackPanel>(FindObjectsInactive.Include);
            if (bag == null) return;
            if (!bag.gameObject.activeInHierarchy) return;
            if (bag.transform.Find("出售道具按钮") != null) return;

            var btn = UiKit.Plate(bag.transform, "出售道具按钮", "出售道具", new Vector2(200f, 62f), Color.white, 22f);
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(140f, 96f);
            btn.onClick.AddListener(() =>
            {
                if (bag.nowItem == null)
                {
                    SettlementToast.Notify("出售：先在背包里点选一件道具", false);
                    return;
                }
                bag.OnSellItem();
            });
        }

        // ---------------- 牌面印记角标 ----------------
        void TryInstallMarkBadges()
        {
            if (board == null) board = FindAnyObjectByType<CardBoardController>(FindObjectsInactive.Include);
            if (board == null) return;

            var field = typeof(CardBoardController).GetField("buttons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var list = field?.GetValue(board) as IList<Button>;
            if (list == null || list.Count == 0) return;

            if (badgeOwner != board || badges.Count != list.Count)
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
                        tmp.fontSize = 34f;
                        tmp.alignment = TextAlignmentOptions.TopLeft;
                        tmp.color = new Color(0.36f, 0.18f, 0.12f, 1f);
                        tmp.raycastTarget = false;
                        var rt = tmp.rectTransform;
                        rt.anchorMin = new Vector2(0f, 1f);
                        rt.anchorMax = new Vector2(0f, 1f);
                        rt.pivot = new Vector2(0f, 1f);
                        rt.anchoredPosition = new Vector2(8f, -6f);
                        rt.sizeDelta = new Vector2(96f, 42f);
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
