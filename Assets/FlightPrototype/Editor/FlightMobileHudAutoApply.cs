using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
static class FlightMobileHudAutoApply
{
    const string AppliedPreference = "JetFighter.MobileFlightHudCanvasApplied.v9";
    const string TargetScene = "Assets/Scenes/SampleScene.unity";
    static bool statusLogged;

    static FlightMobileHudAutoApply()
    {
        EditorApplication.update += TryApply;
    }

    static void TryApply()
    {
        if (EditorPrefs.GetBool(AppliedPreference, false))
        {
            EditorApplication.update -= TryApply;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        Scene scene = SceneManager.GetActiveScene();
        if (!statusLogged)
        {
            Debug.Log($"Mobile flight HUD setup waiting: activeScene='{scene.path}', dirty={scene.isDirty}, playing={EditorApplication.isPlayingOrWillChangePlaymode}.");
            statusLogged = true;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (scene.path != TargetScene || scene.isDirty)
            return;

        try
        {
            FlightMobileHudCanvasBuilder.BuildAndApply();
            EditorPrefs.SetBool(AppliedPreference, true);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            EditorApplication.update -= TryApply;
        }
    }
}
