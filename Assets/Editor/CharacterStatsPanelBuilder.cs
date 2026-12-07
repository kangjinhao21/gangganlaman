using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Kurumi.UI;

namespace Kurumi.EditorTools
{
    /// <summary>
    /// 一次性把「小久的状态」面板搭进当前场景（常驻物件，不是运行时生成）。
    /// 菜单：Tools/GH2026/生成角色状态面板
    /// </summary>
    public static class CharacterStatsPanelBuilder
    {
        private const string RootName = "StatusPanelRoot";

        [MenuItem("Tools/GH2026/生成角色状态面板", false, 20)]
        public static void Build()
        {
            var canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("生成角色状态面板", "当前场景里找不到 Canvas，请先打开游戏场景。", "好");
                return;
            }

            if (canvas.transform.Find(RootName) != null)
            {
                EditorUtility.DisplayDialog("生成角色状态面板", "场景里已经有 " + RootName + " 了，先删掉再生成。", "好");
                return;
            }

            var panelSprite = Resources.Load<Sprite>("UI/panel_warm");
            var buttonSprite = Resources.Load<Sprite>("UI/btn_warm");
            var font = FindFont();
            var brown = new Color(0.30f, 0.17f, 0.12f, 1f);

            // 控制器根节点（常驻，不关）
            var root = new GameObject(RootName, typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            Stretch((RectTransform)root.transform);

            // 显示层（默认关闭）
            var layer = new GameObject("显示层", typeof(RectTransform));
            layer.transform.SetParent(root.transform, false);
            Stretch((RectTransform)layer.transform);

            var dim = NewImage(layer.transform, "遮罩", null, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);

            var window = NewImage(layer.transform, "窗口", panelSprite, Color.white);
            window.type = Image.Type.Sliced;
            window.rectTransform.sizeDelta = new Vector2(1000f, 600f);
            window.rectTransform.anchoredPosition = Vector2.zero;

            var title = NewText(window.transform, "标题", "小久的状态", 38f, brown, TextAlignmentOptions.Center, font);
            title.rectTransform.sizeDelta = new Vector2(700f, 50f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 245f);

            var status = NewText(window.transform, "状态", "", 20f, brown, TextAlignmentOptions.TopLeft, font);
            status.rectTransform.sizeDelta = new Vector2(450f, 400f);
            status.rectTransform.anchoredPosition = new Vector2(-245f, -25f);

            // 历史列表
            var listRoot = NewImage(window.transform, "历史", panelSprite, new Color(1f, 1f, 1f, 0.35f));
            listRoot.type = Image.Type.Sliced;
            listRoot.rectTransform.sizeDelta = new Vector2(430f, 300f);
            listRoot.rectTransform.anchoredPosition = new Vector2(245f, 55f);

            var scroll = listRoot.gameObject.AddComponent<ScrollRect>();

            var viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(listRoot.transform, false);
            var viewportRt = (RectTransform)viewport.transform;
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = new Vector2(10f, 10f);
            viewportRt.offsetMax = new Vector2(-10f, -10f);
            var viewportImage = viewport.AddComponent<Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
            viewport.AddComponent<RectMask2D>();

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = (RectTransform)content.transform;
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = contentRt;
            scroll.viewport = viewportRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            // 行模板（默认隐藏，刷新时复制）
            var row = NewImage(content.transform, "RowTemplate", buttonSprite, Color.white);
            row.type = Image.Type.Sliced;
            var rowRt = row.rectTransform;
            rowRt.sizeDelta = new Vector2(380f, 44f);
            var rowButton = row.gameObject.AddComponent<Button>();
            rowButton.targetGraphic = row;
            var rowLabel = NewText(row.transform, "文字", "道具记录", 19f, brown, TextAlignmentOptions.Center, font);
            Stretch(rowLabel.rectTransform);
            row.gameObject.SetActive(false);

            var detail = NewText(window.transform, "详情", "点上面的记录看详情", 18f, brown, TextAlignmentOptions.TopLeft, font);
            detail.rectTransform.sizeDelta = new Vector2(430f, 130f);
            detail.rectTransform.anchoredPosition = new Vector2(245f, -145f);

            var close = NewImage(window.transform, "关闭", buttonSprite, Color.white);
            close.type = Image.Type.Sliced;
            close.rectTransform.sizeDelta = new Vector2(180f, 44f);
            close.rectTransform.anchoredPosition = new Vector2(0f, -258f);
            var closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = close;
            var closeLabel = NewText(close.transform, "文字", "关闭", 22f, brown, TextAlignmentOptions.Center, font);
            Stretch(closeLabel.rectTransform);

            // 挂脚本并接线
            var component = root.AddComponent<CharacterStatsPanel>();
            var so = new SerializedObject(component);
            so.FindProperty("visibleRoot").objectReferenceValue = layer;
            so.FindProperty("closeButton").objectReferenceValue = closeButton;
            so.FindProperty("statusText").objectReferenceValue = status;
            so.FindProperty("detailText").objectReferenceValue = detail;
            so.FindProperty("content").objectReferenceValue = contentRt;
            so.FindProperty("rowTemplate").objectReferenceValue = rowRt;
            so.ApplyModifiedPropertiesWithoutUndo();

            layer.SetActive(false);

            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Selection.activeGameObject = root;
            Debug.Log("[CharacterStats] 面板已生成到场景，记得 Ctrl+S 保存场景");
        }

        private static TMP_FontAsset FindFont()
        {
            foreach (var text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (text.font != null) return text.font;
            }
            return TMP_Settings.defaultFontAsset;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = true;
            return image;
        }

        private static TextMeshProUGUI NewText(Transform parent, string name, string content, float size, Color color,
                                               TextAlignmentOptions align, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }
    }
}
