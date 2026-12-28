using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class AircraftHudLayoutItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] GameObject resizeHandle;
    [SerializeField] Vector2 defaultPosition;
    [SerializeField] Vector2 defaultSize;
    [SerializeField] bool defaultsCaptured;
    [SerializeField] bool preserveAspectRatio;

    RectTransform rectTransform;
    Outline outline;
    Color normalOutlineColor;
    bool layoutEditing;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        outline = GetComponent<Outline>();
        if (outline != null) normalOutlineColor = outline.effectColor;
        if (!defaultsCaptured) CaptureDefaultLayout();
        LoadSavedLayout();
    }

    public void CaptureDefaultLayout()
    {
        rectTransform = GetComponent<RectTransform>();
        if (rectTransform == null) return;
        defaultPosition = rectTransform.anchoredPosition;
        defaultSize = rectTransform.sizeDelta;
        defaultsCaptured = true;
    }

    public void BindResizeHandle(GameObject handle) => resizeHandle = handle;
    public void SetPreserveAspectRatio(bool preserve) => preserveAspectRatio = preserve;

    public void SetLayoutEditing(bool editing)
    {
        layoutEditing = editing;
        if (resizeHandle != null) resizeHandle.SetActive(editing);
        if (outline != null)
            outline.effectColor = editing ? new Color(0.15f, 0.88f, 1f, 0.95f) : normalOutlineColor;

        AircraftHudHoldButton holdButton = GetComponent<AircraftHudHoldButton>();
        if (holdButton != null) holdButton.SetLayoutEditing(editing);
        AircraftHudPitchSurface pitchSurface = GetComponent<AircraftHudPitchSurface>();
        if (pitchSurface != null) pitchSurface.SetLayoutEditing(editing);
    }

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (!layoutEditing) return;
        EnsureRectTransform();
        float scale = GetCanvasScale();
        rectTransform.anchoredPosition += eventData.delta / scale;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (layoutEditing) SaveLayout();
    }

    public void ResizeBy(Vector2 delta)
    {
        if (!layoutEditing) return;
        EnsureRectTransform();
        RectTransform parent = rectTransform.parent as RectTransform;
        if (parent == null) return;

        Vector2 anchorSize = Vector2.Scale(parent.rect.size, rectTransform.anchorMax - rectTransform.anchorMin);
        Vector2 currentSize = anchorSize + rectTransform.sizeDelta;
        Vector2 nextSize;
        if (preserveAspectRatio)
        {
            // Square flight buttons should change height even when the drag is mostly
            // horizontal (and vice versa). Use the dominant corner movement uniformly.
            float uniformDelta = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) ? delta.x : -delta.y;
            float size = Mathf.Max(72f, Mathf.Min(currentSize.x + uniformDelta, currentSize.y + uniformDelta));
            nextSize = new Vector2(size, size);
        }
        else
        {
            nextSize = new Vector2(Mathf.Max(72f, currentSize.x + delta.x), Mathf.Max(64f, currentSize.y - delta.y));
        }
        rectTransform.sizeDelta = nextSize - anchorSize;
    }

    public void SaveLayout()
    {
        EnsureRectTransform();
        string key = "JetFighter.Hud." + gameObject.name;
        PlayerPrefs.SetFloat(key + ".x", rectTransform.anchoredPosition.x);
        PlayerPrefs.SetFloat(key + ".y", rectTransform.anchoredPosition.y);
        PlayerPrefs.SetFloat(key + ".w", rectTransform.sizeDelta.x);
        PlayerPrefs.SetFloat(key + ".h", rectTransform.sizeDelta.y);
        PlayerPrefs.Save();
    }

    public void ResetLayout()
    {
        EnsureRectTransform();
        rectTransform.anchoredPosition = defaultPosition;
        rectTransform.sizeDelta = defaultSize;
        string key = "JetFighter.Hud." + gameObject.name;
        PlayerPrefs.DeleteKey(key + ".x");
        PlayerPrefs.DeleteKey(key + ".y");
        PlayerPrefs.DeleteKey(key + ".w");
        PlayerPrefs.DeleteKey(key + ".h");
        PlayerPrefs.Save();
    }

    void LoadSavedLayout()
    {
        EnsureRectTransform();
        string key = "JetFighter.Hud." + gameObject.name;
        if (!PlayerPrefs.HasKey(key + ".x")) return;
        rectTransform.anchoredPosition = new Vector2(PlayerPrefs.GetFloat(key + ".x"), PlayerPrefs.GetFloat(key + ".y"));
        rectTransform.sizeDelta = new Vector2(PlayerPrefs.GetFloat(key + ".w"), PlayerPrefs.GetFloat(key + ".h"));
    }

    float GetCanvasScale()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        return canvas == null ? 1f : Mathf.Max(0.01f, canvas.scaleFactor);
    }

    void EnsureRectTransform()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
    }
}
