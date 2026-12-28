using UnityEngine;
using UnityEngine.EventSystems;

public sealed class AircraftScreenTouchInput : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField] AircraftFlightController aircraft;
    int activePointerId = int.MinValue;

    public void Bind(AircraftFlightController target) => aircraft = target;

    void Update()
    {
        if (activePointerId != int.MinValue && AircraftHudHoldButton.AnyButtonHeld)
            FinishGesture();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (activePointerId != int.MinValue || AircraftHudHoldButton.AnyButtonHeld) return;
        activePointerId = eventData.pointerId;
        if (aircraft != null) aircraft.BeginScreenGesture();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId) return;
        if (AircraftHudHoldButton.AnyButtonHeld)
        {
            FinishGesture();
            return;
        }

        if (aircraft != null) aircraft.AddScreenGestureDelta(eventData.delta);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == activePointerId) FinishGesture();
    }

    void OnDisable() => FinishGesture();

    void FinishGesture()
    {
        if (activePointerId == int.MinValue) return;
        activePointerId = int.MinValue;
        if (aircraft != null) aircraft.EndScreenGesture();
    }
}
