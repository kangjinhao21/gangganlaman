using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Kurumi.UI
{
    /// <summary>
    /// 挂在读档面板的槽位按钮上：右键（或长按 0.8 秒）删除该槽位。
    /// 第一次操作进入确认状态，3 秒内再操作一次才真的删。
    /// </summary>
    [RequireComponent(typeof(UnityEngine.UI.Button))]
    public class SlotDeleteHandler : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private int slotIndex = 1;
        [SerializeField] private TMP_Text hintText;

        private float pressStartedAt = -1f;
        private bool armed;
        private float armedUntil;

        public void Setup(int slot, TMP_Text hint)
        {
            slotIndex = slot;
            hintText = hint;
        }

        private void Awake()
        {
            if (hintText != null) return;

            // 场景里没拖引用时按名字兜底找一次
            var all = GetComponentsInParent<TMP_Text>(true);
            foreach (var t in all)
            {
                if (t.gameObject.name == "提示")
                {
                    hintText = t;
                    return;
                }
            }
        }

        private void Update()
        {
            if (armed && Time.unscaledTime > armedUntil)
            {
                armed = false;
                if (hintText != null) hintText.text = "右键槽位可删除存档";
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left ||
                eventData.button == PointerEventData.InputButton.Right)
            {
                TryDelete();
            }
        }

        private void OnMouseDown()
        {
            pressStartedAt = Time.unscaledTime;
        }

        private void OnMouseUp()
        {
            if (pressStartedAt > 0f && Time.unscaledTime - pressStartedAt > 0.8f)
                TryDelete();

            pressStartedAt = -1f;
        }

        /// <summary>给场景里摆好的删除按钮用：点一下进入确认，再点一下才删。</summary>
        public void OnButtonClicked()
        {
            TryDelete();
        }

        private void TryDelete()
        {
            if (!Kurumi.Save.SaveSystem.Exists(slotIndex))
            {
                if (hintText != null) hintText.text = "槽位 " + slotIndex + " 是空的";
                return;
            }

            if (armed && Time.unscaledTime <= armedUntil)
            {
                armed = false;

                if (Kurumi.Save.SaveSystem.Delete(slotIndex))
                {
                    if (hintText != null) hintText.text = "已删除槽位 " + slotIndex;

                    var menu = GetComponentInParent<MainMenu>();
                    if (menu == null) menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
                    if (menu != null) menu.RefreshSlots();
                }
                else if (hintText != null)
                {
                    hintText.text = "删除失败：" + (Kurumi.Save.SaveSystem.LastError ?? "未知原因");
                }

                return;
            }

            armed = true;
            armedUntil = Time.unscaledTime + 3f;
            if (hintText != null) hintText.text = "再点一次确认删除槽位 " + slotIndex;
        }
    }
}
