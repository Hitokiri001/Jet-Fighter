using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

public sealed class AircraftRuntimeProfiler : MonoBehaviour
{
    public Text fpsText;
    public Text frameTimeText;
    public Text cpuText;
    public Text gpuText;
    public Text memoryText;
    public Text graphicsMemoryText;
    public Text bottleneckText;

    readonly FrameTiming[] latestTiming = new FrameTiming[1];
    float smoothedFrameSeconds;
    float uiRefreshTimer;
    float cpuMainThreadMs = -1f;
    float gpuFrameMs = -1f;
    bool timingApiFailed;

    void Update()
    {
        float delta = Time.unscaledDeltaTime;
        if (delta > 0f)
            smoothedFrameSeconds = smoothedFrameSeconds <= 0f ? delta : Mathf.Lerp(smoothedFrameSeconds, delta, 0.12f);

        if (!timingApiFailed)
        {
            try
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, latestTiming) > 0)
                {
                    if (latestTiming[0].cpuMainThreadFrameTime > 0.01)
                        cpuMainThreadMs = (float)latestTiming[0].cpuMainThreadFrameTime;
                    if (latestTiming[0].gpuFrameTime > 0.01)
                        gpuFrameMs = (float)latestTiming[0].gpuFrameTime;
                }
            }
            catch (System.Exception)
            {
                timingApiFailed = true;
            }
        }

        uiRefreshTimer -= delta;
        if (uiRefreshTimer > 0f) return;
        uiRefreshTimer = 0.2f;
        RefreshReadout();
    }

    void RefreshReadout()
    {
        float frameMs = smoothedFrameSeconds * 1000f;
        if (fpsText != null) fpsText.text = smoothedFrameSeconds > 0f ? $"FPS  {1f / smoothedFrameSeconds:0.0}" : "FPS  --";
        if (frameTimeText != null) frameTimeText.text = frameMs > 0f ? $"FRAME  {frameMs:0.0} ms" : "FRAME  -- ms";
        if (cpuText != null) cpuText.text = cpuMainThreadMs > 0f ? $"CPU MAIN  {cpuMainThreadMs:0.0} ms" : "CPU MAIN  --";
        if (gpuText != null) gpuText.text = gpuFrameMs > 0f ? $"GPU  {gpuFrameMs:0.0} ms" : "GPU  N/A";

        float unityMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
        float managedMb = Profiler.GetMonoUsedSizeLong() / (1024f * 1024f);
        long graphicsBytes = Profiler.GetAllocatedMemoryForGraphicsDriver();
        float graphicsMb = graphicsBytes / (1024f * 1024f);
        if (memoryText != null) memoryText.text = $"UNITY  {unityMb:0} MB    MANAGED  {managedMb:0} MB";
        if (graphicsMemoryText != null)
            graphicsMemoryText.text = graphicsBytes > 0 ? $"GRAPHICS  {graphicsMb:0} MB" : "GRAPHICS MEMORY  N/A";

        if (bottleneckText == null) return;
        if (cpuMainThreadMs <= 0f || gpuFrameMs <= 0f)
            bottleneckText.text = "BOTTLENECK  TIMING DATA UNAVAILABLE";
        else if (cpuMainThreadMs > gpuFrameMs * 1.15f)
            bottleneckText.text = "BOTTLENECK  CPU / MAIN THREAD";
        else if (gpuFrameMs > cpuMainThreadMs * 1.15f)
            bottleneckText.text = "BOTTLENECK  GPU";
        else
            bottleneckText.text = "BOTTLENECK  BALANCED / FRAME PACING";
    }
}
