using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 一键构建：菜单 Tools → Build Windows。
/// 也可以命令行调用：Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildWindows
/// </summary>
public static class BuildScript
{
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string ScenePath = "Assets/Scenes/CardTest_A_Final.unity";
    private const string OutputPath = "C:/Users/Lenovo/Desktop/拟股喵喵_win64/拟股喵喵.exe";

    [MenuItem("Tools/Build Windows")]
    public static void BuildWindows()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

        var options = new BuildPlayerOptions
        {
            scenes = new[] { MenuScenePath, ScenePath },
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Build] 成功：{summary.outputPath}（{summary.totalSize / 1024 / 1024} MB，耗时 {summary.totalTime.TotalSeconds:0.0}s）");
            EditorUtility.RevealInFinder(summary.outputPath);
        }
        else
        {
            Debug.LogError($"[Build] 失败：{summary.result}，错误 {summary.totalErrors} 条。");
        }
    }
}
