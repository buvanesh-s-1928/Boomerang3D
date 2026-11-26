#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BoomerangShop.EditorTools
{
    public static class WebGLBuildMenu
    {
        [MenuItem("Tools/Boomerang/Build WebGL For GitHub Pages")]
        public static void BuildWebGLToDocs()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Boomerang3D.unity", true)
            };
            PlayerSettings.productName = "Boomerang Ice Cream 3D";
            PlayerSettings.companyName = "Boomerang";
            PlayerSettings.runInBackground = true;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.emscriptenArgs = "-lembind";

            OptimizeAssetsForWebGL();

            string docsDir = Path.GetFullPath("docs");
            Directory.CreateDirectory(docsDir);
            File.WriteAllText(Path.Combine(docsDir, ".nojekyll"), "");
            string statusFile = Path.Combine(docsDir, ".build_result.txt");
            if (File.Exists(statusFile)) File.Delete(statusFile);

            EditorApplication.delayCall += () => RunDelayedBuild(statusFile);
        }

        private static void OptimizeAssetsForWebGL()
        {
            // Compress heavy meshes (e.g. 126MB jacaranda_tree_1k.fbx) so docs.data.unityweb stays well under GitHub's 100MB limit
            string[] treeModels =
            {
                "Assets/ExternalModels/Street/jacaranda_tree/jacaranda_tree_1k.fbx",
                "Assets/ExternalModels/Interior/potted_plant_01/potted_plant_01_1k.fbx"
            };
            foreach (string path in treeModels)
            {
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi != null && mi.meshCompression != ModelImporterMeshCompression.High)
                {
                    mi.meshCompression = ModelImporterMeshCompression.High;
                    mi.isReadable = false;
                    mi.SaveAndReimport();
                }
            }

            // Apply WebGL Crunch compression across project textures for fast GitHub Pages loading (<50MB bundle)
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in texGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase) || path.Contains("TextMesh Pro"))
                        continue;

                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) continue;

                    var webglSettings = ti.GetPlatformTextureSettings("WebGL");
                    bool needsChange = !webglSettings.overridden || !webglSettings.crunchedCompression || webglSettings.maxTextureSize > 1024;
                    if (needsChange)
                    {
                        webglSettings.name = "WebGL";
                        webglSettings.overridden = true;
                        webglSettings.maxTextureSize = path.Contains("Street") || path.Contains("PBR") ? 512 : 1024;
                        webglSettings.textureCompression = TextureImporterCompression.Compressed;
                        webglSettings.crunchedCompression = true;
                        webglSettings.compressionQuality = 65;
                        ti.SetPlatformTextureSettings(webglSettings);
                        ti.SaveAndReimport();
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static void RunDelayedBuild(string statusFile)
        {
            string indexPath = Path.GetFullPath(Path.Combine("docs", "index.html"));
            string indexBackup = File.Exists(indexPath) ? File.ReadAllText(indexPath) : null;
            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                {
                    Debug.Log("[Boomerang WebGL] Switching active build target to WebGL...");
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
                }

                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Boomerang3D.unity" },
                    locationPathName = "docs",
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None
                };

                Debug.Log("[Boomerang WebGL] Starting WebGL player build into docs/...");
                BuildReport report = BuildPipeline.BuildPlayer(opts);
                var s = report.summary;
                string msg = $"RESULT={s.result}\nTOTAL_SIZE={s.totalSize}\nTOTAL_TIME={s.totalTime}\nERRORS={s.totalErrors}\nWARNINGS={s.totalWarnings}\n";
                if (s.result != BuildResult.Succeeded)
                {
                    foreach (var step in report.steps)
                    {
                        foreach (var m in step.messages)
                        {
                            if (m.type == LogType.Error || m.type == LogType.Exception)
                                msg += $"ERR[{step.name}]: {m.content}\n";
                        }
                    }
                }
                File.WriteAllText(statusFile, msg);
                Debug.Log("[Boomerang WebGL] Build finished: " + msg.Replace("\n", " | "));
            }
            catch (Exception ex)
            {
                File.WriteAllText(statusFile, "EXCEPTION=" + ex);
                Debug.LogError("[Boomerang WebGL] Build failed: " + ex);
            }
            finally
            {
                if (!string.IsNullOrEmpty(indexBackup))
                {
                    File.WriteAllText(indexPath, indexBackup);
                }
                string nojekyllPath = Path.GetFullPath(Path.Combine("docs", ".nojekyll"));
                if (!File.Exists(nojekyllPath))
                {
                    File.WriteAllText(nojekyllPath, "");
                }
            }
        }
    }
}
#endif
