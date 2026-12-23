using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds the Android app into Builds/Android as an .apk that can be copied to a phone and installed.
public static class AndroidBuilder
{
    const string Output = "Builds/Android/DinoBlastOff.apk";

    [MenuItem("Dino Blast-Off/Build Android")]
    public static void Build()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        bool bundle = EditorUserBuildSettings.buildAppBundle;
        EditorUserBuildSettings.buildAppBundle = false;      // a phone installs an .apk; an .aab is only for the Play Store

        var s = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/DinoBlastOff/Scenes/DinoBlastOff.unity" },
            locationPathName = Output,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android
        }).summary;

        EditorUserBuildSettings.buildAppBundle = bundle;
        Debug.Log($"Android build: {s.result} | {s.totalErrors} errors | {s.totalTime:mm\\:ss}");
    }
}
