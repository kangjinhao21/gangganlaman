var root=new UnityEngine.GameObject("UI regression",typeof(UnityEngine.RectTransform));
var checks=new System.Collections.Generic.List<string>();
System.Action<bool,string> check=(v,s)=>{if(!v)throw new System.Exception(s);checks.Add(s);};
System.Func<string,UnityEngine.UI.Button> make=n=>{var g=new UnityEngine.GameObject(n,typeof(UnityEngine.RectTransform),typeof(UnityEngine.CanvasRenderer),typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button));g.transform.SetParent(root.transform,false);var b=g.GetComponent<UnityEngine.UI.Button>();b.targetGraphic=g.GetComponent<UnityEngine.UI.Image>();return b;};
try {
var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
var b=make("Arbitrary transparent interceptor"); b.targetGraphic.color=UnityEngine.Color.clear;b.gameObject.AddComponent<HoverOutline>().OnPointerEnter(e);
check(b.GetComponent<UnityEngine.UI.Outline>()==null && b.targetGraphic.raycastTarget && b.targetGraphic.color.a==0,"Transparent explicit hover: no geometry, raycast preserved");
var r=make("Rectangle");r.gameObject.SetActive(false);var p=r.gameObject.AddComponent<UIEffectProfile>();p.shape=UIEffectProfile.Shape.Rectangle;r.gameObject.SetActive(true);
var h=r.GetComponent<HoverOutline>();h.OnPointerEnter(e);var o=r.GetComponent<UnityEngine.UI.Outline>();check(o.enabled&&o.useGraphicAlpha,"Rectangle hover and alpha");h.OnPointerExit(e);check(!o.enabled,"Pointer exit");h.OnSelect(e);r.gameObject.SetActive(false);r.gameObject.SetActive(true);h.OnPointerExit(e);check(!o.enabled,"Disable clears selection");r.interactable=false;h.OnPointerEnter(e);check(!o.enabled,"Disabled button");r.interactable=true;p.shape=UIEffectProfile.Shape.None;h.OnPointerEnter(e);check(!o.enabled,"None suppresses existing hover");
var d=new UnityEngine.GameObject("Dropdown",typeof(UnityEngine.RectTransform),typeof(TMPro.TMP_Dropdown));d.transform.SetParent(root.transform,false);var item=make("Item");item.transform.SetParent(d.transform,false);item.gameObject.AddComponent<HoverOutline>().OnPointerEnter(e);check(item.GetComponent<UnityEngine.UI.Outline>()==null,"Dropdown descendants excluded");
var parent=make("Excluded");parent.gameObject.AddComponent<IgnoreUIEffects>();var child=make("Nested");child.transform.SetParent(parent.transform,false);child.gameObject.AddComponent<HoverOutline>().OnPointerEnter(e);check(child.GetComponent<UnityEngine.UI.Outline>()==null,"Ignore subtree");
foreach(var path in new[]{"Assets/Prefabs/BackpackItem.prefab","Assets/Prefabs/ShopItem.prefab","Assets/Prefabs/CardButton(具体的卡片).prefab"}) {var clone=UnityEngine.Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path),root.transform);clone.SetActive(true);check(clone.GetComponent<UIEffectProfile>()!=null&&clone.GetComponent<HoverOutline>()!=null,"Dynamic clone: "+path);if(clone.GetComponent<GH.Game.UI.UICardDeal>()!=null||clone.GetComponent<GH.Game.UI.CardFaceFlip>()!=null)check(clone.GetComponent<GH.Game.UI.UIPressEffect>()==null,"Card keeps its own motion");}
return checks;
} finally {UnityEngine.Object.Destroy(root);}

