using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Keeps the game smooth: on a slow computer it draws the 3D world a little less sharp. Text and buttons stay sharp.
// Press F3 to see the numbers. Creates itself when the game starts.
public class FrameCounter : MonoBehaviour
{
    const float WantedFps = 55f, LowestScale = 0.7f;

    bool visible;
    int frames;
    float time, slowest;
    string text = "";

    [RuntimeInitializeOnLoadMethod]
    static void Create() => DontDestroyOnLoad(new GameObject("FrameCounter", typeof(FrameCounter)));

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) visible = !visible;
        frames++;
        time += Time.unscaledDeltaTime;
        slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
        if (time < 1f) return;
        float fps = frames / time;
        var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        // Not in the Editor, because there it would change the settings file. Frames slower than 0.2 s are loading.
        if (!Application.isEditor && fps < WantedFps && slowest < 0.2f)
            urp.renderScale = Mathf.Max(LowestScale, urp.renderScale - 0.1f);
        text = $"{fps:0} fps   slowest {slowest * 1000f:0} ms   {Screen.width}x{Screen.height}   3D {urp.renderScale:P0}";
        frames = 0;
        time = slowest = 0f;
    }

    void OnGUI()
    {
        if (visible) GUI.Box(new Rect(10f, 10f, 400f, 26f), text);
    }
}
