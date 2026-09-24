using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class FishingPokiBuild
{
    [MenuItem("Fishapocalypse/Build Poki WebGL")]
    public static void Build()
    {
        // Unity only includes platform-specific engine references after the target switch/import.
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            Debug.LogError("Select Web in Build Profiles and Switch Platform before building for Poki.");
            return;
        }
        PlayerSettings.WebGL.template = "PROJECT:poki-template";
        PlayerSettings.defaultWebScreenWidth = 540;
        PlayerSettings.defaultWebScreenHeight = 960;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        string output = Path.GetFullPath("Builds/Poki");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "build-result.txt"), "Building Poki WebGL...");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
        string summary = $"{report.summary.result}: {report.summary.totalErrors} errors, " +
            $"{report.summary.totalWarnings} warnings, {report.summary.totalSize} bytes, " +
            $"{report.summary.totalTime.TotalSeconds:F1} seconds.";
        File.WriteAllText(Path.Combine(output, "build-result.txt"), summary);
        if (report.summary.result == BuildResult.Succeeded) Debug.Log("Poki build " + summary);
        else Debug.LogError("Poki build " + summary);
    }
}
