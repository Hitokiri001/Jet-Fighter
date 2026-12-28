using UnityEngine;

[CreateAssetMenu(menuName = "Flight Prototype/Aircraft Flight Config")]
public sealed class AircraftFlightConfig : ScriptableObject
{
    [Header("Engine and speed")]
    [Min(1f)] public float maxSpeed = 180f;
    [Min(10f)] public float maximumAltitude = 5000f;
    [Min(1f)] public float maximumHealth = 100f;
    [Min(0f)] public float thrustAcceleration = 42f;
    [Min(0f)] public float throttleChangeRate = 0.45f;
    [Min(0f)] public float drag = 0.012f;
    [Min(1f)] public float airbrakeDragMultiplier = 3f;
    [Min(1f)] public float afterburnerMultiplier = 1.5f;

    [Header("Sonic boom")]
    [Min(1f)] public float sonicBoomSpeedMultiplier = 2f;
    [Min(0.1f)] public float sonicBoomDuration = 4f;
    [Min(0.1f)] public float sonicBoomRecoveryDuration = 2.5f;
    [Min(0f)] public float sonicBoomCooldown = 8f;

    [Header("Flight response")]
    [Min(0f)] public float liftAcceleration = 18f;
    [Min(1f)] public float stallSpeed = 28f;
    [Min(0f)] public float pitchRate = 75f;
    [Range(1f, 80f)] public float maximumPitchAngle = 35f;
    [Min(0f)] public float pitchLevelRate = 18f;
    [Min(0.01f)] public float mousePitchDegreesPerPixel = 0.15f;
    [Min(0f)] public float mousePitchReleaseDelay = 0.35f;
    [Min(0.01f)] public float mouseTurnDegreesPerPixel = 0.15f;
    [Min(0f)] public float mouseTurnReleaseDelay = 0.25f;
    [Min(0f)] public float rollRate = 110f;
    [Min(0f)] public float yawRate = 35f;
    [Range(0f, 80f)] public float maximumBankAngle = 35f;
    [Min(0f)] public float bankResponse = 2.5f;
    [Min(0f)] public float controlSmoothing = 5f;
    [Min(0f)] public float angularDamping = 2f;
    [Min(0f)] public float altitudeLimitStrength = 12f;

    [Header("Camera")]
    public Vector3 chaseOffset = new Vector3(0f, 4f, -12f);
    [Min(0f)] public float cameraDamping = 0.7f;
    [Min(0f)] public float cameraLookAhead = 20f;
}
