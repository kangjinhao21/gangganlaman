using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GH.Game.UI;

/// <summary>Explicit opt-in inherited by prefab clones; unmarked runtime controls receive no effects.</summary>
[DisallowMultipleComponent]
public sealed class UIEffectProfile : MonoBehaviour
{
    public enum Shape { None, Rectangle, Circle }
    public Shape shape = Shape.None;
    public bool press = true;

    public static bool IsDropdownContent(Component component)
    {
        for (Transform t = component.transform; t != null; t = t.parent)
            if (t.GetComponent<TMP_Dropdown>() != null || t.GetComponent<Dropdown>() != null) return true;
        return false;
    }

    public static bool IsExcluded(Component component)
    {
        return component.GetComponentInParent<IgnoreUIEffects>(true) != null || IsDropdownContent(component);
    }

    public static bool CanOutline(Component owner, Graphic graphic)
    {
        var profile = owner.GetComponent<UIEffectProfile>();
        return !IsExcluded(owner) && (profile == null || profile.shape == Shape.Rectangle)
            && owner.GetComponent<CloseButtonHoverRing>() == null && graphic != null
            && !IsExcluded(graphic) && graphic.color.a > 0f;
    }

    private void OnEnable()
    {
        if (shape == Shape.None || IsExcluded(this)) return;
        var button = GetComponent<Button>();
        if (button == null) return;
        if (shape == Shape.Rectangle && CanOutline(this, button.targetGraphic))
        {
            var hover = GetComponent<HoverOutline>() ?? gameObject.AddComponent<HoverOutline>();
            hover.SetTarget(button.targetGraphic);
        }
        if (shape == Shape.Circle && GetComponent<CloseButtonHoverRing>() == null)
            gameObject.AddComponent<CloseButtonHoverRing>();
        if (press && GetComponent<UICardDeal>() == null && GetComponent<CardFaceFlip>() == null
            && GetComponent<UIPressEffect>() == null)
            gameObject.AddComponent<UIPressEffect>();
    }
}
