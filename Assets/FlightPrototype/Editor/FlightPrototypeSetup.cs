using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

public static class FlightPrototypeSetup
{
    [MenuItem("Jet Fighter/Setup Selected Aircraft for Flight")]
    static void SetupSelectedAircraft()
    {
        GameObject aircraft = Selection.activeGameObject;
        if (aircraft == null)
        {
            EditorUtility.DisplayDialog("Flight setup", "Select the aircraft root in the Hierarchy first.", "OK");
            return;
        }

        if (aircraft.GetComponent<Rigidbody>() == null)
            Undo.AddComponent<Rigidbody>(aircraft);
        Rigidbody body = aircraft.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.mass = 12000f;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.angularDrag = 2f;
        }
        if (aircraft.GetComponent<Collider>() == null)
        {
            Renderer[] renderers = aircraft.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds localBounds = new Bounds(aircraft.transform.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
                foreach (Renderer renderer in renderers)
                {
                    Bounds worldBounds = renderer.bounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 point = new Vector3(
                            (corner & 1) == 0 ? worldBounds.min.x : worldBounds.max.x,
                            (corner & 2) == 0 ? worldBounds.min.y : worldBounds.max.y,
                            (corner & 4) == 0 ? worldBounds.min.z : worldBounds.max.z);
                        localBounds.Encapsulate(aircraft.transform.InverseTransformPoint(point));
                    }
                }
                BoxCollider collider = Undo.AddComponent<BoxCollider>(aircraft);
                collider.center = localBounds.center;
                collider.size = localBounds.size;
            }
        }
        if (aircraft.GetComponent<AircraftFlightController>() == null)
            Undo.AddComponent<AircraftFlightController>(aircraft);

        AircraftFlightConfig config = AssetDatabase.LoadAssetAtPath<AircraftFlightConfig>("Assets/FlightPrototype/DefaultFlightConfig.asset");
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<AircraftFlightConfig>();
            AssetDatabase.CreateAsset(config, "Assets/FlightPrototype/DefaultFlightConfig.asset");
            AssetDatabase.SaveAssets();
        }
        var serializedController = new SerializedObject(aircraft.GetComponent<AircraftFlightController>());
        serializedController.FindProperty("config").objectReferenceValue = config;
        InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/New Controls.inputactions");
        serializedController.FindProperty("inputActions").objectReferenceValue = controls;
        serializedController.ApplyModifiedProperties();

        EditorUtility.SetDirty(aircraft);
        Selection.activeGameObject = aircraft;
        EditorUtility.DisplayDialog("Flight setup", "Flight physics and controls were added. Enter Play mode to fly.", "OK");
    }

    [MenuItem("Jet Fighter/Setup Selected Aircraft for Flight", true)]
    static bool ValidateSetupSelectedAircraft() => Selection.activeGameObject != null;
}
