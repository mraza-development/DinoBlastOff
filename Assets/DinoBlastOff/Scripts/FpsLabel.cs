using UnityEngine;

// Draws the F3 numbers from FrameCounter. It is enabled only while they are on screen,
// because any enabled script with OnGUI makes Unity run IMGUI every frame.
public class FpsLabel : MonoBehaviour
{
    public string text = "Measuring...";

    void OnGUI() => GUI.Box(new Rect(10f, 10f, 400f, 26f), text);
}
