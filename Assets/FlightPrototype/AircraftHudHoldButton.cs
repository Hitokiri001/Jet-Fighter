using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public enum MobileFlightControl
{
    ThrottleUp,
    ThrottleDown,
    TurnLeft,
    TurnRight
}

public sealed class AircraftHudHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    static readonly HashSet<int> activeControlPointers = new HashSet<int>();

    [SerializeField] AircraftFlightController aircraft;
    [SerializeField] MobileFlightControl control;

    readonly HashSet<int> activePointers = new HashSet<int>();
    bool layoutEditing;

    public static bool AnyButtonHeld => activeControlPointers.Count > 0;

    public void Bind(AircraftFlightController target, MobileFlightControl holdControl)
    {
        aircraft = target;
        control = holdControl;
    }

    public void SetLayoutEditing(bool editing)
    {
        layoutEditing = editing;
        if (editing) ReleaseAll();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (layoutEditing) return;
        if (activePointers.Add(eventData.pointerId)) activeControlPointers.Add(eventData.pointerId);
        if (aircraft != null) aircraft.SetMobileHold(control, true);
    }

    public void OnPointerUp(PointerEventData eventData) => Release(eventData.pointerId);
    public void OnPointerExit(PointerEventData eventData) => Release(eventData.pointerId);

    void Release(int pointerId)
    {
        if (activePointers.Remove(pointerId)) activeControlPointers.Remove(pointerId);
        if (aircraft != null) aircraft.SetMobileHold(control, activePointers.Count > 0);
    }

    void OnDisable()
    {
        ReleaseAll();
    }

    void ReleaseAll()
    {
        foreach (int pointerId in activePointers) activeControlPointers.Remove(pointerId);
        activePointers.Clear();
        if (aircraft != null) aircraft.SetMobileHold(control, false);
    }
}
