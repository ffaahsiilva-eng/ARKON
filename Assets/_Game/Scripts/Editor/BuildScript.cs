using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Survival2D.Editor
{
    public static class BuildScript
    {
        private const string MainScenePath = "Assets/_Game/Scenes/HadesStyle.unity";
        private const string OutputExePath = "Builds/Win64/HadesRoguelike.exe";

        [MenuItem("Survival2D/Optimize Textures & Meshes (Compact Build)")]
        public static void OptimizeBuildAssets()
        {
            int texCount = 0;
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Game/Textures", "Assets/_Game/Resources/Textures" });
            for (int i = 0; i < texGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;

                bool changed = false;
                if (ti.maxTextureSize > 1024) { ti.maxTextureSize = 1024; changed = true; }
                if (!ti.crunchedCompression) { ti.crunchedCompression = true; changed = true; }
                if (ti.compressionQuality != 75) { ti.compressionQuality = 75; changed = true; }
                if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; changed = true; }

                if (changed)
                {
                    ti.SaveAndReimport();
                    texCount++;
                }
            }

            int modelCount = 0;
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Game/Models" });
            for (int i = 0; i < modelGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(modelGuids[i]);
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) continue;

                bool changed = false;
                if (mi.meshCompression < ModelImporterMeshCompression.Medium)
                {
                    mi.meshCompression = ModelImporterMeshCompression.Medium;
                    changed = true;
                }
                if (mi.importCameras) { mi.importCameras = false; changed = true; }
                if (mi.importLights) { mi.importLights = false; changed = true; }

                if (changed)
                {
                    mi.SaveAndReimport();
                    modelCount++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[BuildScript] Otimização concluída: {texCount} texturas compactadas (1024px Crunch) e {modelCount} modelos com MeshCompression.Medium.");
        }

        [MenuItem("Survival2D/Build Windows Executable")]
        public static void BuildWin64()
        {
            if (!File.Exists(MainScenePath))
            {
                Debug.LogError($"[BuildScript] Cena principal não encontrada: {MainScenePath}");
                return;
            }

            OptimizeBuildAssets();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Medium);

            string fullDir = Path.GetFullPath(Path.GetDirectoryName(OutputExePath) ?? "Builds/Win64");
            Directory.CreateDirectory(fullDir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = OutputExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC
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
