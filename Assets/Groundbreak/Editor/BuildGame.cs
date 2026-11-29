using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Groundbreak.EditorTools
{
    /// <summary>
    /// One-click Windows build: menu Groundbreak → Build Windows (64-bit), or from the command line
    /// <c>Unity.exe -batchmode -projectPath &lt;project&gt; -executeMethod Groundbreak.EditorTools.BuildGame.BuildWindows -logFile Logs/build.log</c>.
    /// Writes <c>Builds/Groundbreak/Groundbreak.exe</c> from a minimal empty scene (GameBootstrap builds the world from code).
    ///
    /// Player-only shader problem: the game makes every material at runtime with <c>Shader.Find</c>, so no scene or asset
    /// references Standard, the terrain shader, skyboxes or particles and a build would strip them (pink world). Before
    /// building, this writes throwaway "keep" materials into a Resources folder (one per shader / keyword set the code enables,
    /// GPU instancing on) so exactly those shaders and variants are compiled in, and deletes them after the build. Fog stripping
    /// is set to keep linear + exp + exp2 because the game turns fog on at runtime (the empty scene has none).
    /// This lives in an Editor folder outside Scripts/Groundbreak.asmdef, so it compiles into Assembly-CSharp-Editor
    /// (never into the player) and can see the Groundbreak assembly.
    /// </summary>
    public static class BuildGame
    {
        public const string ScenePath = "Assets/Groundbreak/Scenes/Main.unity";
        const string KeepRoot = "Assets/Groundbreak/BuildShaderKeep";
        const string KeepDir = KeepRoot + "/Resources/GBShaderKeep";

        public static string OutputPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Builds", "Groundbreak", "Groundbreak.exe");

        [MenuItem("Groundbreak/Build Windows (64-bit)")]
        public static void BuildWindows()
        {
            bool ok = false;
            try { ok = Build(); }
            catch (Exception e) { Debug.LogException(e); }
            Debug.Log(ok ? "[BuildGame] BUILD SUCCEEDED: " + OutputPath : "[BuildGame] BUILD FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build()
        {
            EnsureScene();
            KeepFogVariants();
            MakeShaderKeepMaterials();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = OutputPath,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None,
                };
                var report = BuildPipeline.BuildPlayer(opts);
                var s = report.summary;
                Debug.Log($"[BuildGame] result {s.result} · {s.outputPath} · {s.totalSize / 1048576f:0.0} MB · {s.totalErrors} errors · {s.totalWarnings} warnings · {s.totalTime}");
                return s.result == BuildResult.Succeeded;
            }
            finally
            {
                AssetDatabase.DeleteAsset(KeepRoot);
                AssetDatabase.Refresh();
            }
        }

        /// <summary>Creates (if missing) and saves the minimal empty scene used as the only build scene.</summary>
        public static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("Could not save " + ScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[BuildGame] created " + ScenePath);
        }

        /// <summary>Fog is switched on at runtime (linear by Materials, exp2 by SiteLook): keep all fog variants instead of
        /// stripping by the (fog-less) build scene.</summary>
        static void KeepFogVariants()
        {
            var so = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            var strip = so.FindProperty("m_FogStripping");
            if (strip == null) { Debug.LogWarning("[BuildGame] m_FogStripping not found"); return; }
            strip.intValue = 1; // custom
            foreach (var k in new[] { "m_FogKeepLinear", "m_FogKeepExp", "m_FogKeepExp2" }) { var p = so.FindProperty(k); if (p != null) p.boolValue = true; }
            if (so.ApplyModifiedPropertiesWithoutUndo()) AssetDatabase.SaveAssets();
        }

        static void MakeShaderKeepMaterials()
        {
            AssetDatabase.DeleteAsset(KeepRoot);
            Directory.CreateDirectory(KeepDir);
            AssetDatabase.Refresh();
            int n = 0;
            void Mat(string shaderName, string name, params string[] keywords)
            {
                var sh = Shader.Find(shaderName);
                if (sh == null) { Debug.LogWarning("[BuildGame] shader not found: " + shaderName); return; }
                var m = new Material(sh) { name = name, enableInstancing = true };
                foreach (var k in keywords) if (!string.IsNullOrEmpty(k)) m.EnableKeyword(k);
                AssetDatabase.CreateAsset(m, $"{KeepDir}/{name}.mat");
                n++;
            }

            // Standard: every combination of the keywords the code enables (alpha mode x normal map x emission x
            // smoothness-in-albedo-alpha x detail).
            string[] alpha = { "", "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON" };
            string[] feats = { "_NORMALMAP", "_EMISSION", "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", "_DETAIL_MULX2" };
            for (int a = 0; a < alpha.Length; a++)
                for (int bits = 0; bits < 1 << feats.Length; bits++)
                {
                    var kw = new System.Collections.Generic.List<string> { alpha[a] };
                    for (int f = 0; f < feats.Length; f++) if ((bits & (1 << f)) != 0) kw.Add(feats[f]);
                    Mat("Standard", $"standard_{a}_{bits:00}", kw.ToArray());
                }
            Mat("Groundbreak/Terrain", "terrain");
            Mat("Legacy Shaders/Particles/Alpha Blended", "particles_alpha");
            Mat("Unlit/Color", "unlit_color");
            Mat("Sprites/Default", "sprites_default");
            Mat("Skybox/Procedural", "sky_procedural", "_SUNDISK_HIGH_QUALITY");
            Mat("Skybox/Panoramic", "sky_panoramic");
            Mat("Skybox/Panoramic", "sky_panoramic_latlong", "_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            AssetDatabase.SaveAssets();
            Debug.Log($"[BuildGame] {n} shader keep materials written to {KeepDir}");
        }
    }
}
