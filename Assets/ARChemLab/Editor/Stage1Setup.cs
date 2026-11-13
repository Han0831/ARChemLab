using System;
using System.IO;
using System.Linq;
using ARChemLab;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace ARChemLab.Editor
{
    public static class Stage1Setup
    {
        private const string Root = "Assets/ARChemLab";
        public const string ScenePath = Root + "/Scenes/Stage1_SurfaceDetection.unity";

        [MenuItem("AR ChemLab/Stage 1/Create Surface Detection Scene")]
        public static void CreateScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            if (File.Exists(ScenePath))
                throw new InvalidOperationException("Stage 1 scene already exists. Open it from Assets/ARChemLab/Scenes.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Prefabs");
            AssetDatabase.Refresh();
            if (!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Text).Assembly);
                AssetDatabase.ImportPackage(Path.Combine(package.resolvedPath,
                    "Package Resources/TMP Essential Resources.unitypackage"), false);
            }
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (font == null)
                font = TMP_Settings.defaultFontAsset;
            if (font == null)
                throw new InvalidOperationException("Import Window > TextMeshPro > Import TMP Essential Resources, then retry.");

            ConfigureIOS();
            ConfigureRenderers();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Selection.activeGameObject = null;
            RunMenu("GameObject/XR/AR Session");
            Selection.activeGameObject = null;
            RunMenu("GameObject/XR/XR Origin (Mobile AR)");
            var origin = Selection.activeGameObject.GetComponent<XROrigin>();
            origin.CameraYOffset = 0;
            var planes = origin.gameObject.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;

            Selection.activeGameObject = null;
            RunMenu("GameObject/XR/AR Default Plane");
            var planeObject = Selection.activeGameObject;
            planeObject.name = "DetectedHorizontalPlane";
            planes.planePrefab = PrefabUtility.SaveAsPrefabAsset(planeObject,
                Root + "/Prefabs/DetectedHorizontalPlane.prefab");
            UnityEngine.Object.DestroyImmediate(planeObject);

            var canvasObject = new GameObject("Surface Test UI", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            var safeArea = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
            safeArea.SetParent(canvasObject.transform, false);
            safeArea.anchorMin = Vector2.zero;
            safeArea.anchorMax = Vector2.one;
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
            var panel = new GameObject("Status Panel", typeof(RectTransform), typeof(Image));
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.SetParent(safeArea, false);
            panelRect.anchorMin = new Vector2(0, 1);
            panelRect.anchorMax = Vector2.one;
            panelRect.pivot = new Vector2(0.5f, 1);
            panelRect.offsetMin = new Vector2(24, -270);
            panelRect.offsetMax = new Vector2(-24, -24);
            panel.GetComponent<Image>().color = new Color(0.025f, 0.055f, 0.09f, 0.85f);
            var label = new GameObject("Surface Status", typeof(RectTransform), typeof(TextMeshProUGUI));
            var text = label.GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(panelRect, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(24, 16);
            text.rectTransform.offsetMax = new Vector2(-24, -16);
            text.font = font;
            text.fontSize = 32;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = "AR ChemLab | Surface Test\nRun on an iPhone to test horizontal surface detection.";
            var status = canvasObject.AddComponent<ARSurfaceStatus>();
            var serialized = new SerializedObject(status);
            serialized.FindProperty("planeManager").objectReferenceValue = planes;
            serialized.FindProperty("statusText").objectReferenceValue = text;
            serialized.FindProperty("safeAreaPanel").objectReferenceValue = safeArea;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath)
                .Select(s => new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(scenes).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Stage 1 setup complete: " + ScenePath);
        }

        [MenuItem("AR ChemLab/Stage 1/Switch to iOS")]
        public static void SwitchToIOS()
        {
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS))
                throw new InvalidOperationException("Could not switch to iOS. Check iOS Build Support installation.");
        }

        [MenuItem("AR ChemLab/Stage 1/Build iOS Xcode Project")]
        public static void BuildIOS()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                throw new InvalidOperationException("Run AR ChemLab > Stage 1 > Switch to iOS first, then wait for compilation.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            const string output = "Builds/Stage1-iOS";
            if (Directory.Exists(output))
                throw new InvalidOperationException("Builds/Stage1-iOS already exists. Use File > Build Profiles to select another output folder.");
            // Use the installed full Xcode toolchain for this Editor process only.
            const string developerDirectory = "/Applications/Xcode.app/Contents/Developer";
            if (Directory.Exists(developerDirectory))
                Environment.SetEnvironmentVariable("DEVELOPER_DIR", developerDirectory);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.iOS,
                options = BuildOptions.Development
            });
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Stage 1 iOS export failed. Check Console and Editor.log.");
            Debug.Log("[AR ChemLab] iOS export succeeded: " + Path.GetFullPath(output));
        }

        private static void RunMenu(string path)
        {
            if (!EditorApplication.ExecuteMenuItem(path))
                throw new InvalidOperationException("Missing Unity menu: " + path);
        }

        private static void ConfigureIOS()
        {
            PlayerSettings.iOS.cameraUsageDescription = "AR ChemLab uses the camera to detect real surfaces for chemistry learning.";
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.jiachen.archemlab");
            PlayerSettings.productName = "AR ChemLab";

            if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(
                XRGeneralSettings.k_SettingsKey, out var settings))
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(settings, Root + "/IOSXRSettings.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
            }
            if (!settings.HasManagerSettingsForBuildTarget(BuildTargetGroup.iOS))
                settings.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.iOS);
            var general = settings.SettingsForBuildTarget(BuildTargetGroup.iOS);
            general.InitManagerOnStart = true;
            if (!XRPackageMetadataStore.AssignLoader(general.Manager,
                "UnityEngine.XR.ARKit.ARKitLoader", BuildTargetGroup.iOS))
                throw new InvalidOperationException("Could not enable ARKit loader.");
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.Manager);
            EditorUtility.SetDirty(settings);
        }

        private static void ConfigureRenderers()
        {
            foreach (var path in new[] { "Assets/Settings/Mobile_Renderer.asset", "Assets/Settings/PC_Renderer.asset" })
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (renderer == null)
                    throw new InvalidOperationException("Expected URP renderer: " + path);
                if (renderer.rendererFeatures.OfType<ARBackgroundRendererFeature>().Any())
                    continue;
                var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                feature.name = "AR Camera Background";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                EditorUtility.SetDirty(renderer);
            }
        }
    }
}
