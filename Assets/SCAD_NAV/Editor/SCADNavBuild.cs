using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace SCADNav.EditorTools
{
    /// <summary>
    /// One-click project setup and Android APK build for SCAD NAV.
    ///
    ///   Menu:  SCAD NAV > 1. Setup Project
    ///          SCAD NAV > 2. Build Android APK (Release)
    ///   CLI :  Unity -batchmode -quit -projectPath &lt;path&gt; -buildTarget Android
    ///                -executeMethod SCADNav.EditorTools.SCADNavBuild.BuildAndroidRelease
    ///
    /// Setup imports the TextMeshPro essentials, creates the Inter SDF font assets, creates the main
    /// scene, registers it in Build Settings and applies the Android player settings.
    /// </summary>
    [InitializeOnLoad]
    public static class SCADNavBuild
    {
        public const string ScenePath = "Assets/SCAD_NAV/Scenes/Main.unity";
        public const string FontsFolder = "Assets/SCAD_NAV/Resources/Fonts";
        public const string IconPath = "Assets/SCAD_NAV/Art/AppIcon/scadnav_app_icon.png";
        public const string PackageId = "edu.simats.scadnav";
        public const string ProductName = "SCAD NAV";
        // 1.0.26 limits QR checkpoints to the SCAD and SCLAS entrances.
        public const string Version = "1.0.37";
        public const int VersionCode = 38;
        public const string OutputFolder = "Builds/Android";

        static readonly string[] FontNames = { "Inter-Regular", "Inter-Medium", "Inter-SemiBold", "Inter-Bold" };
        const string AutoSetupKey = "SCADNav.AutoSetupDone";

        static SCADNavBuild()
        {
            // Run the setup automatically when the project is opened (and again after the domain reload
            // that importing the TextMeshPro essentials causes), at most a few times per editor session.
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (IsSetupComplete()) return;
                int attempts = SessionState.GetInt(AutoSetupKey, 0);
                if (attempts >= 3) return;
                SessionState.SetInt(AutoSetupKey, attempts + 1);
                Debug.Log("[SCAD NAV] Setting up the project (TMP essentials, fonts, scene, player settings)...");
                Setup(false);
            };
        }

        // ------------------------------------------------------------------ menu

        [MenuItem("SCAD NAV/1. Setup Project", false, 1)]
        public static void SetupMenu()
        {
            Setup(true);
        }

        [MenuItem("SCAD NAV/2. Build Android APK (Release)", false, 2)]
        public static void BuildMenu()
        {
            var path = Build(false);
            if (path != null) EditorUtility.RevealInFinder(path);
        }

        [MenuItem("SCAD NAV/3. Build && Run on connected device", false, 3)]
        public static void BuildAndRunMenu()
        {
            Build(true);
        }

        [MenuItem("SCAD NAV/Open Main Scene", false, 20)]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            EditorSceneManager.OpenScene(ScenePath);
        }

        // ------------------------------------------------------------------ batch mode entry point

        /// <summary>Command-line entry point. Exits with code 1 on failure.</summary>
        public static void BuildAndroidRelease()
        {
            string path = null;
            try
            {
                path = Build(false);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            if (Application.isBatchMode) EditorApplication.Exit(path != null ? 0 : 1);
        }

        public static void EnsureGuidePrefabs()
        {
            const string sourceDir = "Assets/SCAD_NAV/Art/Models/Guides";
            const string outDir = "Assets/SCAD_NAV/Resources/Models/Guides";
            const string matDir = outDir + "/Materials";
            const string texDir = sourceDir + "/Textures";

            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SCAD_NAV/Resources/Shaders/ARGuideTextured.shader");
            if (shader == null) shader = Shader.Find("SCADNav/ARGuideTextured");
            if (shader == null)
            {
                Debug.LogError("[SCAD NAV] Missing shader Assets/SCAD_NAV/Resources/Shaders/ARGuideTextured.shader");
                return;
            }

            Directory.CreateDirectory(outDir);
            Directory.CreateDirectory(matDir);

            foreach (var guide in new[] { "Eleven", "Hopper" })
            {
                string fbxPath = sourceDir + "/" + guide + ".fbx";
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbx == null)
                {
                    Debug.LogWarning("[SCAD NAV] Guide FBX not found at " + fbxPath);
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                foreach (var cam in instance.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(cam.gameObject);
                foreach (var light in instance.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(light.gameObject);

                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                for (int rIndex = 0; rIndex < renderers.Length; rIndex++)
                {
                    var renderer = renderers[rIndex];
                    var srcMats = renderer.sharedMaterials;
                    var dstMats = new Material[srcMats.Length];
                    for (int mIndex = 0; mIndex < srcMats.Length; mIndex++)
                    {
                        var src = srcMats[mIndex];
                        string rawName = src != null ? src.name : (guide + "_Mat" + mIndex);
                        string safeName = string.Concat(rawName.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'));
                        if (string.IsNullOrEmpty(safeName)) safeName = "Mat" + mIndex;
                        string matPath = matDir + "/" + guide + "_" + safeName + ".mat";

                        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (mat == null)
                        {
                            mat = new Material(shader);
                            AssetDatabase.CreateAsset(mat, matPath);
                        }
                        else
                        {
                            mat.shader = shader;
                        }

                        Texture tex = src != null && src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                        bool isLashes = rawName.IndexOf("lash", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (tex == null && isLashes)
                            tex = AssetDatabase.LoadAssetAtPath<Texture>(texDir + "/T_Lashes_A.png");
                        if (tex == null && guide == "Hopper")
                            tex = AssetDatabase.LoadAssetAtPath<Texture>(texDir + "/Hawkins Police Officer - Hopper_d.png");

                        mat.SetTexture("_MainTex", tex);
                        if (isLashes)
                        {
                            mat.SetColor("_Color", new Color(0.10f, 0.06f, 0.05f, 1f));
                            mat.EnableKeyword("_ALPHATEST_ON");
                            mat.SetFloat("_Cutoff", 0.35f);
                        }
                        else
                        {
                            mat.SetColor("_Color", Color.white);
                            mat.DisableKeyword("_ALPHATEST_ON");
                        }
                        EditorUtility.SetDirty(mat);
                        dstMats[mIndex] = mat;
                    }
                    renderer.sharedMaterials = dstMats;
                }

                string prefabPath = outDir + "/" + guide + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                UnityEngine.Object.DestroyImmediate(instance);
                Debug.Log("[SCAD NAV] Built guide prefab: " + prefabPath);
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ setup

        public static bool IsSetupComplete()
        {
            return TmpEssentialsPresent() && FontNames.All(n => File.Exists(FontsFolder + "/" + n + " SDF.asset"))
                   && File.Exists(ScenePath) && EditorBuildSettings.scenes.Any(s => s.path == ScenePath)
                   && PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android) == PackageId;
        }

        public static void Setup(bool verbose)
        {
            Setup(verbose, 0);
        }

        static void Setup(bool verbose, int retry)
        {
            EnsureTmpEssentials();
            if (!TmpEssentialsPresent())
            {
                if (retry >= 20)
                {
                    Fail("TextMeshPro essentials could not be imported. Use Window > TextMeshPro > Import TMP Essential Resources, then run SCAD NAV > Setup Project.");
                    return;
                }
                // The essentials package can finish importing a few editor ticks later; retry shortly.
                EditorApplication.delayCall += () => Setup(verbose, retry + 1);
                return;
            }
            CreateFontAssets();
            EnsureGuidePrefabs();
            if (!File.Exists(ScenePath)) CreateScene();
            RegisterScene();
            ApplyPlayerSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[SCAD NAV] Project setup complete.");
            if (verbose)
                EditorUtility.DisplayDialog("SCAD NAV", "Project setup complete.\n\nUse SCAD NAV > Build Android APK to build.", "OK");
        }

        static bool TmpEssentialsPresent()
        {
            return AssetDatabase.FindAssets("t:TMP_Settings").Length > 0
                   && Shader.Find("TextMeshPro/Mobile/Distance Field") != null;
        }

        static void EnsureTmpEssentials()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0) return;
            Debug.Log("[SCAD NAV] Importing TextMeshPro Essential Resources...");
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
        }

        /// <summary>Creates dynamic Inter SDF font assets (with atlas + material sub-assets) for runtime use.</summary>
        static void CreateFontAssets()
        {
            foreach (var name in FontNames)
            {
                string assetPath = FontsFolder + "/" + name + " SDF.asset";
                if (File.Exists(assetPath)) continue;
                var font = AssetDatabase.LoadAssetAtPath<Font>(FontsFolder + "/" + name + ".ttf");
                if (font == null)
                {
                    Debug.LogError("[SCAD NAV] Missing font file " + FontsFolder + "/" + name + ".ttf");
                    continue;
                }
                var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (fa == null)
                {
                    Debug.LogError("[SCAD NAV] Could not create font asset for " + name);
                    continue;
                }
                fa.name = name + " SDF";
                AssetDatabase.CreateAsset(fa, assetPath);
                var atlas = fa.atlasTexture;
                if (atlas != null)
                {
                    atlas.name = name + " Atlas";
                    AssetDatabase.AddObjectToAsset(atlas, fa);
                }
                if (fa.material != null)
                {
                    fa.material.name = name + " Material";
                    AssetDatabase.AddObjectToAsset(fa.material, fa);
                }
                EditorUtility.SetDirty(fa);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(assetPath);
                Debug.Log("[SCAD NAV] Created " + assetPath);
            }
        }

        static void CreateScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var app = new GameObject("SCAD NAV App");
            app.AddComponent<SCADNav.Core.AppManager>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[SCAD NAV] Created scene " + ScenePath);
        }

        static void RegisterScene()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            foreach (var s in scenes.Skip(1)) s.enabled = false;   // only the SCAD NAV scene ships
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "SIMATS University";
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageId);
            PlayerSettings.Android.bundleVersionCode = VersionCode;
#if UNITY_6000_0_OR_NEWER
            // Unity 6's Android build profile was retaining "Both" even though
            // this app uses the legacy StandaloneInputModule only.
            PlayerSettings.SetPropertyInt("activeInputHandler", 0, BuildTargetGroup.Android);
#endif
            // ARCore's Unity provider requires OpenGL ES 3; Vulkan-only builds are rejected.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
#if UNITY_2023_1_OR_NEWER
            // Classic Activity entry point (the camera bridge and JNI helpers use UnityPlayer.currentActivity).
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
#endif
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Low);

            // Portrait only
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // UI is designed in sRGB hex colours; gamma keeps them exact. Draw under the notch (SafeArea handles insets).
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.startInFullscreen = false;
            PlayerSettings.statusBarHidden = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color32(8, 8, 11, 255);

            // App icon
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null)
            {
                int count = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Android).Length;
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, Enumerable.Repeat(icon, count).ToArray());
            }
            else Debug.LogWarning("[SCAD NAV] App icon not found at " + IconPath);

            // Optional release keystore from environment variables (otherwise Unity signs with the debug key).
            string ks = Environment.GetEnvironmentVariable("SCADNAV_KEYSTORE");
            if (!string.IsNullOrEmpty(ks) && File.Exists(ks))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ks;
                PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("SCADNAV_KEYSTORE_PASS") ?? "";
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("SCADNAV_KEY_ALIAS") ?? "";
                PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("SCADNAV_KEY_PASS") ?? "";
            }
        }

        // ------------------------------------------------------------------ build

        /// <summary>Builds the release APK. Returns the APK path, or null on failure.</summary>
        public static string Build(bool autoRun)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Fail("Android Build Support is not installed for this Unity version (Unity Hub > Installs > Add modules).");
                return null;
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                Debug.Log("[SCAD NAV] Switching build target to Android...");
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                {
                    Fail("Could not switch the build target to Android.");
                    return null;
                }
            }

            Setup(false);
            if (!IsSetupComplete())
            {
                Fail("Project setup is incomplete (see Console). Run SCAD NAV > Setup Project and retry.");
                return null;
            }

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            Directory.CreateDirectory(OutputFolder);
            string apk = Path.GetFullPath(Path.Combine(OutputFolder, "SCAD_NAV_v" + Version + ".apk"));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = autoRun ? BuildOptions.AutoRunPlayer : BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Fail("APK build " + summary.result + " with " + summary.totalErrors + " error(s). See the Console for details.");
                return null;
            }
            Debug.Log("[SCAD NAV] APK built: " + apk + " (" + (summary.totalSize / (1024f * 1024f)).ToString("0.0") + " MB)");
            return apk;
        }

        static void Fail(string message)
        {
            Debug.LogError("[SCAD NAV] " + message);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("SCAD NAV build", message, "OK");
        }
    }

    /// <summary>Import settings for SCAD NAV art: UI sprites without mipmaps, high quality.</summary>
    public class SCADNavTextureImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith("Assets/SCAD_NAV/Art/Models/Guides/Textures/"))
            {
                var tex = (TextureImporter)assetImporter;
                tex.textureType = assetPath.EndsWith("_N.png", StringComparison.OrdinalIgnoreCase)
                    ? TextureImporterType.NormalMap
                    : TextureImporterType.Default;
                tex.mipmapEnabled = true;
                tex.textureCompression = TextureImporterCompression.CompressedHQ;
                tex.maxTextureSize = 1024;
                return;
            }
            if (!assetPath.StartsWith("Assets/SCAD_NAV/Resources/Art/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.spritePixelsPerUnit = 100f;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = assetPath.Contains("/Backgrounds/") ? 2048 : 1024;
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/SCAD_NAV/Art/Models/Guides/") &&
                !assetPath.StartsWith("Assets/SCAD_NAV/Resources/Models/Guides/")) return;
            var model = (ModelImporter)assetImporter;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            model.materialLocation = ModelImporterMaterialLocation.InPrefab;
            model.importAnimation = false;
            model.isReadable = false;
        }
    }
}
