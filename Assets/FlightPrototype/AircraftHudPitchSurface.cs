using UnityEngine;
using UnityEngine.EventSystems;

public sealed class AircraftHudPitchSurface : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    [SerializeField] AircraftFlightController aircraft;
    bool layoutEditing;

    public void Bind(AircraftFlightController target) => aircraft = target;
    public void SetLayoutEditing(bool editing) => layoutEditing = editing;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!layoutEditing && aircraft != null) aircraft.AddTouchPitchDelta(eventData.delta.y);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!layoutEditing && aircraft != null) aircraft.AddTouchPitchDelta(eventData.delta.y);
    }
}
