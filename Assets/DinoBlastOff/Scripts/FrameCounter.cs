using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Keeps the game smooth: on a slow computer it draws the 3D world a little less sharp. Text and buttons stay sharp.
// Press F3 to see the numbers. Creates itself when the game starts.
public class FrameCounter : MonoBehaviour
{
    const float WantedFps = 55f, LowestScale = 0.7f;

    int frames;
    float time, slowest;
    FpsLabel label;

    [RuntimeInitializeOnLoadMethod]
    static void Create() => DontDestroyOnLoad(new GameObject("FrameCounter", typeof(FrameCounter)));

    // Profiler fix: Unity runs the IMGUI system every frame for any enabled script that has OnGUI,
    // even when it draws nothing (748 bytes of garbage and about 0.26 ms a frame). So the drawing
    // lives in its own component, which is switched on only while the numbers are shown.
    void Awake()
    {
        label = gameObject.AddComponent<FpsLabel>();
        label.enabled = false;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) label.enabled = !label.enabled;
        frames++;
        time += Time.unscaledDeltaTime;
        slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
        if (time < 1f) return;
        float fps = frames / time;
        var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        // Not in the Editor, because there it would change the settings file. Frames slower than 0.2 s are loading.
        if (!Application.isEditor && fps < WantedFps && slowest < 0.2f)
            urp.renderScale = Mathf.Max(LowestScale, urp.renderScale - 0.1f);
        if (label.enabled) label.text = $"{fps:0} fps   slowest {slowest * 1000f:0} ms   {Screen.width}x{Screen.height}   3D {urp.renderScale:P0}";
        frames = 0;
        time = slowest = 0f;
    }
}
