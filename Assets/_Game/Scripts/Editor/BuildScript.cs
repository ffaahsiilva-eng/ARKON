using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Survival2D.Editor
{
    public static class BuildScript
    {
        private const string MainScenePath = "Assets/_Game/Scenes/HadesStyle.unity";
        private const string OutputExePath = "Builds/Win64/HadesRoguelike.exe";

        [MenuItem("Survival2D/Build Windows Executable")]
        public static void BuildWin64()
        {
            if (!File.Exists(MainScenePath))
            {
                Debug.LogError($"[BuildScript] Cena principal não encontrada: {MainScenePath}");
                return;
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;

            string fullDir = Path.GetFullPath(Path.GetDirectoryName(OutputExePath) ?? "Builds/Win64");
            Directory.CreateDirectory(fullDir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = OutputExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildScript] Build concluída com sucesso: {Path.GetFullPath(OutputExePath)} ({report.summary.totalSize / (1024f * 1024f):F1} MB)");
            }
            else
            {
                Debug.LogError($"[BuildScript] Falha na build: {report.summary.result} (Erros: {report.summary.totalErrors})");
            }
        }
    }
}
