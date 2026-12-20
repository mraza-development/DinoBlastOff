using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

// Menu (Play mode): Dino Blast-Off > Testing > Profile 5 Seconds
// Records 5 seconds with the Unity Profiler, then logs the game's own scripts that allocate the
// most garbage (GC Alloc) and take the most time, averaged per frame. The frames stay in the
// Profiler window (Window > Analysis > Profiler) for screenshots.
public static class ProfileReport
{
    const double Seconds = 5.0;

    [MenuItem("Dino Blast-Off/Testing/Profile 5 Seconds")]
    static void Profile()
    {
        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.profileEditor = false;
        ProfilerDriver.enabled = true;
        double end = EditorApplication.timeSinceStartup + Seconds;
        EditorApplication.CallbackFunction wait = null;
        wait = () =>
        {
            if (EditorApplication.timeSinceStartup < end) return;
            EditorApplication.update -= wait;
            ProfilerDriver.enabled = false;
            Report();
        };
        EditorApplication.update += wait;
        Debug.Log("Profiling for 5 seconds...");
    }

    [MenuItem("Dino Blast-Off/Testing/Profile 5 Seconds", true)]
    static bool CanProfile() => EditorApplication.isPlaying;

    static void Report()
    {
        var gc = new Dictionary<string, float>();
        var ms = new Dictionary<string, float>();
        float frameGc = 0f;
        int frames = 0;
        var children = new List<int>();

        for (int f = ProfilerDriver.firstFrameIndex; f <= ProfilerDriver.lastFrameIndex; f++)
        {
            using var view = ProfilerDriver.GetHierarchyFrameDataView(f, 0,
                HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnGcMemory, false);
            if (view == null || !view.valid) continue;
            frames++;
            int root = view.GetRootItemID();
            frameGc += view.GetItemColumnDataAsFloat(root, HierarchyFrameDataView.columnGcMemory);
            var stack = new Stack<int>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                string name = view.GetItemName(id);
                if (name.EndsWith("[Invoke]"))  // a script's Update, LateUpdate, FixedUpdate ...
                {
                    gc[name] = gc.GetValueOrDefault(name) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                    ms[name] = ms.GetValueOrDefault(name) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime);
                }
                view.GetItemChildren(id, children);
                foreach (int c in children) stack.Push(c);
            }
        }
        if (frames == 0) { Debug.LogWarning("Profile: no frames recorded"); return; }

        var lines = new List<string> { $"PROFILE over {frames} frames. All GC Alloc per frame: {frameGc / frames:0} bytes" };
        lines.Add("Most GC Alloc per frame:");
        lines.AddRange(gc.OrderByDescending(p => p.Value).Take(6).Select(p => $"   {p.Value / frames,8:0} B   {p.Key}"));
        lines.Add("Most time per frame:");
        lines.AddRange(ms.OrderByDescending(p => p.Value).Take(6).Select(p => $"   {p.Value / frames,8:0.000} ms   {p.Key}"));
        Debug.Log(string.Join("\n", lines));
    }
}
