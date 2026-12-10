using System;
using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// F3 测试面板：改现金/时间/欠款/信用点，强制或清空事件。
    /// 全部走反射，字段改名也只会在日志里报错，不会让编译挂掉。
    /// </summary>
    public class DebugPanel : MonoBehaviour
    {
        static readonly Color TextColor = new Color(0.24f, 0.14f, 0.12f, 1f);

        RectTransform root;
        TMP_InputField input;
        TMP_Text log;
        bool built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindAnyObjectByType<DebugPanel>() != null) return;
            var go = new GameObject("DebugPanel");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugPanel>();
        }

        void Update()
        {
            bool pressed = false;
            try
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null) pressed = kb.f3Key.wasPressedThisFrame;
                else pressed = Input.GetKeyDown(KeyCode.F3);
            }
            catch
            {
                pressed = Input.GetKeyDown(KeyCode.F3);
            }

            if (pressed) Toggle();
        }

        void Toggle()
        {
            EnsureBuilt();
            bool show = !root.gameObject.activeSelf;
            root.gameObject.SetActive(show);
            if (show) root.SetAsLastSibling();
        }

        void EnsureBuilt()
        {
            if (built) return;
            built = true;

            var canvas = FindAnyObjectByType<Canvas>();
            var parent = canvas != null ? canvas.transform : transform;

            root = UiKit.Node("测试面板", parent);
            root.anchorMin = new Vector2(0f, 0.5f);
            root.anchorMax = new Vector2(0f, 0.5f);
            root.pivot = new Vector2(0f, 0.5f);
            root.anchoredPosition = new Vector2(24f, 0f);
            root.sizeDelta = new Vector2(420f, 560f);

            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = UiKit.Panel;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(1f, 0.99f, 0.95f, 0.97f);

            var title = UiKit.Text(root, "标题", "测试面板（F3 开关）", 26f, TextColor, TextAlignmentOptions.Center);
            var titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -18f);
            titleRt.sizeDelta = new Vector2(-24f, 40f);

            log = UiKit.Text(root, "日志", "", 20f, TextColor, TextAlignmentOptions.TopLeft);
            var logRt = log.rectTransform;
            logRt.anchorMin = new Vector2(0f, 0f);
            logRt.anchorMax = new Vector2(1f, 0f);
            logRt.pivot = new Vector2(0.5f, 0f);
            logRt.anchoredPosition = new Vector2(0f, 56f);
            logRt.sizeDelta = new Vector2(-32f, 110f);

            // 数值输入框
            var inputGo = new GameObject("数值输入", typeof(RectTransform));
            inputGo.transform.SetParent(root, false);
            var inputRt = (RectTransform)inputGo.transform;
            inputRt.anchorMin = new Vector2(0f, 1f);
            inputRt.anchorMax = new Vector2(1f, 1f);
            inputRt.pivot = new Vector2(0.5f, 1f);
            inputRt.anchoredPosition = new Vector2(0f, -66f);
            inputRt.sizeDelta = new Vector2(-40f, 48f);
            var inputBg = inputGo.AddComponent<Image>();
            inputBg.sprite = UiKit.Button;
            inputBg.type = Image.Type.Sliced;
            inputBg.color = new Color(1f, 0.95f, 0.86f, 1f);

            input = inputGo.AddComponent<TMP_InputField>();
            var textGo = new GameObject("文本", typeof(RectTransform));
            textGo.transform.SetParent(inputGo.transform, false);
            var textRt = (RectTransform)textGo.transform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(14f, 6f);
            textRt.offsetMax = new Vector2(-14f, -6f);
            var text = textGo.AddComponent<TextMeshProUGUI>();
            text.font = UiKit.Font;
            text.fontSize = 22f;
            text.color = TextColor;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            input.textComponent = text;
            input.text = "1000";

            float y = -132f;
            Row("现金设为", y, SetMoney); y -= 50f;
            Row("欠款设为", y, SetDebt); y -= 50f;
            Row("剩余时间设为", y, SetTime); y -= 50f;
            Row("信用点加", y, AddCredit); y -= 50f;

            SmallButton("事件：强制来一个", new Vector2(0f, -352f), ForceEvent);
            SmallButton("事件：清空全部", new Vector2(0f, -404f), ClearEvents);
            SmallButton("+1000 现金", new Vector2(0f, -456f), () =>
            {
                CallStatic("Kurumi.Economy.CreditEconomy", "Add", 0);
                SetMoneyValue(ReadNumber(0m));
            });

            root.gameObject.SetActive(false);
        }

        void Row(string label, float y, Action act)
        {
            var t = UiKit.Text(root, label, label, 21f, TextColor, TextAlignmentOptions.MidlineLeft);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(22f, y);
            rt.sizeDelta = new Vector2(200f, 44f);

            var btn = UiKit.Plate(root, label + "应用", "应用", new Vector2(110f, 44f), Color.white, 20f);
            var brt = (RectTransform)btn.transform;
            brt.anchorMin = new Vector2(1f, 1f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(-22f, y + 4f);
            btn.onClick.AddListener(() => act());
        }

        void SmallButton(string label, Vector2 pos, Action act)
        {
            var btn = UiKit.Plate(root, label, label, new Vector2(300f, 44f), Color.white, 20f);
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            btn.onClick.AddListener(() => act());
        }

        // ---------------- 工具 ----------------
        decimal ReadNumber(decimal fallback)
        {
            if (input == null) return fallback;
            return decimal.TryParse(input.text, out var v) ? v : fallback;
        }

        void Say(string msg)
        {
            if (log != null) log.text = msg;
            Debug.Log("[DebugPanel] " + msg);
        }

        static object GetMember(object target, string name)
        {
            if (target == null) return null;
            var t = target.GetType();
            var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null) return p.GetValue(target);
            var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null) return f.GetValue(target);
            return null;
        }

        static bool SetMember(object target, string name, object value)
        {
            if (target == null) return false;
            var t = target.GetType();
            var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null && p.CanWrite)
            {
                p.SetValue(target, Convert.ChangeType(value, Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType));
                return true;
            }
            var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null)
            {
                f.SetValue(target, Convert.ChangeType(value, Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType));
                return true;
            }
            return false;
        }

        static object CallStatic(string typeName, string method, params object[] args)
        {
            var t = Type.GetType(typeName);
            if (t == null) return null;
            var m = t.GetMethod(method, BindingFlags.Static | BindingFlags.Public);
            return m?.Invoke(null, args);
        }

        // ---------------- 具体操作 ----------------
        void SetMoneyValue(decimal value)
        {
            var stock = FindAnyObjectByType<StockController>();
            if (stock == null) { Say("没找到 StockController"); return; }
            if (SetMember(stock, "Money", value)) Say("现金 = " + value);
            else Say("设置现金失败：没有可写 Money 成员");
        }

        void SetMoney()
        {
            SetMoneyValue(ReadNumber(0m));
        }

        void SetDebt()
        {
            var debt = FindAnyObjectByType<DebtController>();
            if (debt == null) { Say("没找到 DebtController"); return; }
            decimal v = ReadNumber(0m);
            bool ok = SetMember(debt, "Debt", v) || SetMember(debt, "debt", v) || SetMember(debt, "CurrentDebt", v) || SetMember(debt, "currentDebt", v);
            Say(ok ? "欠款 = " + v : "设置欠款失败：没找到字段（可以先看 DebtController 的字段名）");
        }

        void SetTime()
        {
            var tc = FindAnyObjectByType<TimeController>();
            if (tc == null) { Say("没找到 TimeController"); return; }
            int v = (int)ReadNumber(0m);
            bool ok = SetMember(tc, "timeLeft", v) || SetMember(tc, "remaining", v) || SetMember(tc, "Remaining", v) || SetMember(tc, "timeRemaining", v);
            Say(ok ? "剩余时间 = " + v : "设置时间失败：没找到可写字段");
        }

        void AddCredit()
        {
            int v = (int)ReadNumber(0m);
            CallStatic("Kurumi.Economy.CreditEconomy", "Add", v);
            Say("信用点 +" + v);
        }

        void ForceEvent()
        {
            var mec = FindAnyObjectByType<MarketEventController>();
            if (mec == null) { Say("没找到 MarketEventController"); return; }
            var t = mec.GetType();
            var m = t.GetMethod("TriggerRandomEvent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                 ?? t.GetMethod("TriggerEvent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                 ?? t.GetMethod("StartOneEvent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null) { Say("没有可直接调用的事件触发方法"); return; }
            m.Invoke(mec, null);
            Say("已触发：" + m.Name);
        }

        void ClearEvents()
        {
            var mec = FindAnyObjectByType<MarketEventController>();
            if (mec == null) { Say("没找到 MarketEventController"); return; }
            var t = mec.GetType();
            int cleared = 0;
            foreach (var name in new[] { "live", "activeEvents", "active" })
            {
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f?.GetValue(mec) is IList list)
                {
                    cleared += list.Count;
                    list.Clear();
                    break;
                }
            }
            Say(cleared > 0 ? "清空了 " + cleared + " 个事件" : "没有清到事件（字段名可能不同）");
        }
    }
}
