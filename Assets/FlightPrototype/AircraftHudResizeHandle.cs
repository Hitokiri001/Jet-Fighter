using UnityEngine;
using UnityEngine.EventSystems;

public sealed class AircraftHudResizeHandle : MonoBehaviour, IDragHandler, IEndDragHandler
{
    [SerializeField] AircraftHudLayoutItem owner;

    public void Bind(AircraftHudLayoutItem layoutItem) => owner = layoutItem;

    public void OnDrag(PointerEventData eventData)
    {
        if (owner == null) return;
        Canvas canvas = owner.GetComponentInParent<Canvas>();
        float scale = canvas == null ? 1f : Mathf.Max(0.01f, canvas.scaleFactor);
        owner.ResizeBy(eventData.delta / scale);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (owner != null) owner.SaveLayout();
    }
}
