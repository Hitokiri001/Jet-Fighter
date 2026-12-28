using UnityEngine;
using UnityEngine.UI;

public sealed class AircraftMobileHud : MonoBehaviour
{
    [Header("Aircraft")]
    public AircraftFlightController aircraft;

    [Header("Telemetry")]
    public Text speedText;
    public Text altitudeText;
    public Text throttleText;
    public Text engineStatusText;
    public Text healthText;
    public Text sonicStatusText;
    public Image speedFill;
    public Image healthFill;
    public Image sonicCooldownFill;

    [Header("Buttons")]
    public Button engineButton;
    public Text engineButtonText;
    public Button sonicBoomButton;
    public Text sonicBoomButtonText;

    [Header("Settings")]
    public Button settingsButton;
    public GameObject settingsPanel;
    public Button editLayoutButton;
    public Button resetLayoutButton;
    public Button resumeButton;
    public Button exitButton;
    public GameObject layoutToolbar;
    public Button layoutDoneButton;
    public AircraftHudLayoutItem[] layoutItems;

    [Header("Mini profiler")]
    public Button profilerButton;
    public GameObject profilerPanel;
    public Button profilerCloseButton;

    bool layoutEditing;

    void OnEnable()
    {
        if (engineButton != null) engineButton.onClick.AddListener(ToggleEngine);
        if (sonicBoomButton != null) sonicBoomButton.onClick.AddListener(UseSonicBoom);
        if (settingsButton != null) settingsButton.onClick.AddListener(ToggleSettings);
        if (editLayoutButton != null) editLayoutButton.onClick.AddListener(BeginLayoutEdit);
        if (resetLayoutButton != null) resetLayoutButton.onClick.AddListener(ResetLayout);
        if (resumeButton != null) resumeButton.onClick.AddListener(CloseSettings);
        if (exitButton != null) exitButton.onClick.AddListener(ExitGame);
        if (layoutDoneButton != null) layoutDoneButton.onClick.AddListener(EndLayoutEdit);
        if (profilerButton != null) profilerButton.onClick.AddListener(ToggleProfiler);
        if (profilerCloseButton != null) profilerCloseButton.onClick.AddListener(CloseProfiler);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (layoutToolbar != null) layoutToolbar.SetActive(false);
        if (profilerPanel != null) profilerPanel.SetActive(false);
        Refresh();
    }

    void OnDisable()
    {
        if (engineButton != null) engineButton.onClick.RemoveListener(ToggleEngine);
        if (sonicBoomButton != null) sonicBoomButton.onClick.RemoveListener(UseSonicBoom);
        if (settingsButton != null) settingsButton.onClick.RemoveListener(ToggleSettings);
        if (editLayoutButton != null) editLayoutButton.onClick.RemoveListener(BeginLayoutEdit);
        if (resetLayoutButton != null) resetLayoutButton.onClick.RemoveListener(ResetLayout);
        if (resumeButton != null) resumeButton.onClick.RemoveListener(CloseSettings);
        if (exitButton != null) exitButton.onClick.RemoveListener(ExitGame);
        if (layoutDoneButton != null) layoutDoneButton.onClick.RemoveListener(EndLayoutEdit);
        if (profilerButton != null) profilerButton.onClick.RemoveListener(ToggleProfiler);
        if (profilerCloseButton != null) profilerCloseButton.onClick.RemoveListener(CloseProfiler);
    }

    void Update() => Refresh();

    void ToggleEngine()
    {
        if (aircraft != null) aircraft.ToggleEngine();
        Refresh();
    }

    void UseSonicBoom()
    {
        if (aircraft != null) aircraft.TrySonicBoom();
        Refresh();
    }

    void ToggleSettings()
    {
        if (settingsPanel == null || layoutEditing) return;
        if (profilerPanel != null) profilerPanel.SetActive(false);
        settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    void CloseSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    void BeginLayoutEdit()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        layoutEditing = true;
        if (layoutToolbar != null) layoutToolbar.SetActive(true);
        if (layoutItems == null) return;
        foreach (AircraftHudLayoutItem item in layoutItems)
            if (item != null) item.SetLayoutEditing(true);
        Refresh();
    }

    void EndLayoutEdit()
    {
        layoutEditing = false;
        if (layoutItems != null)
            foreach (AircraftHudLayoutItem item in layoutItems)
                if (item != null) item.SetLayoutEditing(false);
        if (layoutToolbar != null) layoutToolbar.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
        Refresh();
    }

    void ResetLayout()
    {
        if (layoutItems != null)
            foreach (AircraftHudLayoutItem item in layoutItems)
                if (item != null) item.ResetLayout();
    }

    void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void ToggleProfiler()
    {
        if (profilerPanel == null || layoutEditing) return;
        if (settingsPanel != null) settingsPanel.SetActive(false);
        profilerPanel.SetActive(!profilerPanel.activeSelf);
    }

    void CloseProfiler()
    {
        if (profilerPanel != null) profilerPanel.SetActive(false);
    }

    void Refresh()
    {
        if (aircraft == null) return;

        float maxSpeed = Mathf.Max(1f, aircraft.MaximumSpeed);
        if (speedText != null) speedText.text = $"{aircraft.Airspeed:000} <size=16>m/s</size>";
        if (altitudeText != null) altitudeText.text = $"ALT  {aircraft.transform.position.y:0000} m";
        if (throttleText != null) throttleText.text = $"THR  {aircraft.Throttle * 100f:000}%";
        if (engineStatusText != null)
        {
            if (!aircraft.EngineRunning) engineStatusText.text = "ENGINE OFF  •  PARKED";
            else if (aircraft.IsStalled) engineStatusText.text = "STALL  •  LOW AIRSPEED";
            else if (aircraft.SonicBoomBoosting) engineStatusText.text = "SONIC BOOM ACTIVE";
            else engineStatusText.text = "ENGINE ON  •  FLIGHT READY";
        }

        if (healthText != null) healthText.text = $"HULL  {aircraft.Health:0}/{aircraft.MaximumHealth:0}";
        if (healthFill != null) healthFill.fillAmount = aircraft.HealthNormalized;
        if (speedFill != null) speedFill.fillAmount = Mathf.Clamp01(aircraft.Airspeed / (maxSpeed * aircraft.SonicBoomSpeedMultiplier));

        if (engineButtonText != null) engineButtonText.text = aircraft.EngineRunning ? "STOP" : "START";
        if (engineButton != null) engineButton.interactable = !layoutEditing;
        if (sonicBoomButtonText != null) sonicBoomButtonText.text = aircraft.SonicBoomBoosting ? "2× ACTIVE" : "2× BOOST";
        if (sonicBoomButton != null) sonicBoomButton.interactable = !layoutEditing && aircraft.SonicBoomReady;
        if (settingsButton != null) settingsButton.interactable = !layoutEditing;
        if (profilerButton != null) profilerButton.interactable = !layoutEditing;
        if (layoutItems != null)
            foreach (AircraftHudLayoutItem item in layoutItems)
            {
                if (item == null) continue;
                Button itemButton = item.GetComponent<Button>();
                if (itemButton != null) itemButton.interactable = !layoutEditing;
            }
        if (sonicStatusText != null)
        {
            if (!aircraft.EngineRunning) sonicStatusText.text = "ENGINE OFF";
            else if (aircraft.SonicBoomBoosting) sonicStatusText.text = $"BOOST  {aircraft.SonicBoomTimeRemaining:0.0}s";
            else if (aircraft.SonicBoomTimeRemaining > 0f) sonicStatusText.text = $"RECOVER  {aircraft.SonicBoomTimeRemaining:0.0}s";
            else if (aircraft.SonicBoomCooldownRemaining > 0f) sonicStatusText.text = $"RECHARGE  {aircraft.SonicBoomCooldownRemaining:0.0}s";
            else sonicStatusText.text = "READY";
        }
        if (sonicCooldownFill != null)
            sonicCooldownFill.fillAmount = aircraft.SonicBoomCooldownNormalized;
    }
}
