using System;
using Kurumi.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>开始菜单的“选择天数模式”面板。只在解锁了 7 天以外的模式时弹出。</summary>
    public class ModeSelectPanel : MonoBehaviour
    {
        private static ModeSelectPanel instance;
        private Action onPicked;

        public static void Show(Action picked)
        {
            if (instance == null)
            {
                var go = new GameObject("ModeSelectPanel", typeof(RectTransform));
                instance = go.AddComponent<ModeSelectPanel>();
            }
            instance.onPicked = picked;
            instance.Build();
            instance.gameObject.SetActive(true);
            Debug.Log("[ModeSelect] 天数模式面板已打开，已解锁：" +
                      string.Join("/", System.Array.FindAll(GameMode.Order, GameMode.IsUnlocked)));
        }

        private void Build()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            var canvas = FindCanvas();
            if (canvas == null)
            {
                Debug.LogError("[ModeSelect] 找不到 Canvas，面板无法显示");
                return;
            }
            transform.SetParent(canvas, false);
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            root.SetAsLastSibling();

            var block = UiKit.Node("遮罩", transform);
            block.anchorMin = Vector2.zero;
            block.anchorMax = Vector2.one;
            block.offsetMin = Vector2.zero;
            block.offsetMax = Vector2.zero;
            var blockImage = block.gameObject.AddComponent<Image>();
            blockImage.color = new Color(0f, 0f, 0f, 0.55f);

            var window = UiKit.PanelImage(transform, "窗口", new Vector2(660f, 470f), Color.white);
            window.rectTransform.anchoredPosition = Vector2.zero;

            var title = UiKit.Text(window.transform, "标题", "选择天数模式", 40f, new Color(0.35f, 0.20f, 0.14f, 1f));
            title.rectTransform.sizeDelta = new Vector2(600f, 60f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 175f);

            var tip = UiKit.Text(window.transform, "提示", "通关一档会解锁下一档", 20f, new Color(0.45f, 0.30f, 0.24f, 1f));
            tip.rectTransform.sizeDelta = new Vector2(600f, 30f);
            tip.rectTransform.anchoredPosition = new Vector2(0f, 138f);

            int index = 0;
            foreach (int days in GameMode.Order)
            {
                int captured = days;
                bool unlocked = GameMode.IsUnlocked(days);
                string label = unlocked
                    ? GameMode.Label(days) + (days == GameMode.Selected ? "  （上次选择）" : "")
                    : GameMode.Label(days) + "   🔒";

                var btn = UiKit.Plate(window.transform, "模式" + days, label, new Vector2(420f, 54f),
                                      unlocked ? new Color(0.32f, 0.18f, 0.12f, 1f) : new Color(0.62f, 0.58f, 0.55f, 1f), 26f);
                var rt = (RectTransform)btn.transform;
                rt.anchoredPosition = new Vector2(0f, 80f - index * 62f);
                btn.interactable = unlocked;
                if (unlocked) btn.onClick.AddListener(() => Pick(captured));
                index++;
            }

            var cancel = UiKit.Plate(window.transform, "取消", "取消", new Vector2(200f, 48f), new Color(0.32f, 0.18f, 0.12f, 1f), 24f);
            ((RectTransform)cancel.transform).anchoredPosition = new Vector2(0f, -185f);
            cancel.onClick.AddListener(Close);
        }

        private void Pick(int days)
        {
            GameMode.Select(days);
            Close();
            onPicked?.Invoke();
        }

        private void Close()
        {
            gameObject.SetActive(false);
        }

        private static Transform FindCanvas()
        {
            var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            return canvas != null ? canvas.transform : null;
        }
    }
}
