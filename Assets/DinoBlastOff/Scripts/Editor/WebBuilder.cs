using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds the browser version into Builds/Web, then puts the Editor back on the platform it was on.
public static class WebBuilder
{
    const string Output = "Builds/Web";
    const string Trigger = "Temp/build_web.flag";    // lets a script start one build when the Editor next loads
    const string Result = "Temp/web_result.txt";

    [InitializeOnLoadMethod]
    static void StartFromTrigger()
    {
        if (Application.isBatchMode || !File.Exists(Trigger)) return;
        File.Delete(Trigger);
        EditorApplication.delayCall += Build;
    }

    [MenuItem("Dino Blast-Off/Build Web")]
    public static void Build()
    {
        var before = EditorUserBuildSettings.activeBuildTarget;
        // Gzip with a fallback plays on any web host, even one that does not send the right headers.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/DinoBlastOff/Scenes/DinoBlastOff.unity" },
            locationPathName = Output,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL
        };
        var report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        string text = $"{s.result} | {s.totalErrors} errors | {s.totalSize / 1048576f:0.0} MB | {s.totalTime:mm\\:ss}";
        File.WriteAllText(Result, text);
        Debug.Log("Web build: " + text);

        if (s.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(Output + "/index.html");
        if (EditorUserBuildSettings.activeBuildTarget != before)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(before), before);
    }
}
