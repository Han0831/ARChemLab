using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARChemLab.Editor
{
    public static class Stage2Setup
    {
        private const string Root = "Assets/ARChemLab";
        public const string ScenePath = Root + "/Scenes/Stage2_ChemLab.unity";
        internal static readonly Color Ink = new Color(0.035f, 0.065f, 0.095f, 0.97f);
        internal static readonly Color Muted = new Color(0.60f, 0.69f, 0.73f);
        internal static readonly Color Mint = new Color(0.51f, 0.92f, 0.77f);
        internal static readonly Color Coral = new Color(1f, 0.60f, 0.48f);
        private static TMP_FontAsset font;
        private static Sprite rounded;
        private static Sprite circle;

        // Loads the shared font and sprites so later stages can build UI with Box and Label.
        internal static void LoadStyle()
        {
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            rounded = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/UI/RoundedPanel.png");
            circle = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/UI/Disc.png");
        }

        [MenuItem("AR ChemLab/Stage 2/Create Lab Interface")]
        public static void CreateScene()
        {
            if (File.Exists(ScenePath))
                throw new InvalidOperationException("Stage 2 already exists. Open Assets/ARChemLab/Scenes/Stage2_ChemLab.unity.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Root + "/UI");
            Directory.CreateDirectory(Root + "/Elements");
            AssetDatabase.Refresh();
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            rounded = MakeSprite("RoundedPanel", 24);
            circle = MakeSprite("Disc", 48);
            if (!AssetDatabase.CopyAsset(Stage1Setup.ScenePath, ScenePath))
                throw new InvalidOperationException("Could not copy the existing AR scene.");
            var scene = EditorSceneManager.OpenScene(ScenePath);
            UnityEngine.Object.DestroyImmediate(GameObject.Find("Surface Test UI"));
            var planes = UnityEngine.Object.FindFirstObjectByType<ARPlaneManager>();
            // Track every plane internally, but do not render expanding/merging debug polygons.
            planes.planePrefab = null;
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            var raycasts = planes.gameObject.AddComponent<ARRaycastManager>();
            var marker = CreateMarker();
            var canvas = new GameObject("ChemLab UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0;
            var safe = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(canvas.transform, false);
            safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;

            var header = Box(safe, "Header", 28, 24, 1024, 132, Ink);
            Box(header.transform, "Brand disc", 24, 24, 70, 70, new Color(0.11f, 0.23f, 0.25f), circle);
            Label(header.transform, "Brand symbol", "a", 40, 24, 42, 62, 48, Mint, FontStyles.Bold);
            Label(header.transform, "Brand", "AR CHEMLAB", 116, 24, 540, 48, 39, Color.white, FontStyles.Bold);
            Label(header.transform, "Tagline", "A little space. A world of chemistry.", 118, 78, 700, 32, 23, Muted);
            var badge = Box(header.transform, "Tracking badge", 740, 38, 256, 48, new Color(0.09f, 0.15f, 0.18f));
            var status = Label(badge.transform, "Tracking status", "SCANNING", 12, 7, 232, 34, 21, Mint, FontStyles.Bold);
            status.alignment = TextAlignmentOptions.Center;
            var objective = Box(safe, "Experiment brief", 28, 172, 1024, 116, new Color(0.035f, 0.065f, 0.095f, 0.85f));
            Label(objective.transform, "Eyebrow", "EXPERIMENT 01   /   MAKING WATER", 24, 16, 800, 30, 21, Mint, FontStyles.Bold);
            Label(objective.transform, "Equation", "2H<sub>2</sub> + O<sub>2</sub>   >   2H<sub>2</sub>O", 24, 49, 830, 52, 35, Color.white);

            var aim = new GameObject("Surface Target", typeof(RectTransform)).GetComponent<RectTransform>();
            aim.SetParent(safe, false);
            aim.anchorMin = aim.anchorMax = new Vector2(0.5f, 0.64f);
            aim.sizeDelta = new Vector2(110, 110); aim.anchoredPosition = Vector2.zero;
            // Four open corners retain visibility of the real surface beneath the target.
            foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 })
            {
                var horizontal = Box(aim, "Target corner", x < 0 ? 0 : 84, y > 0 ? 0 : 106, 26, 4, Mint, null, false);
                var vertical = Box(aim, "Target corner", x < 0 ? 0 : 106, y > 0 ? 0 : 84, 4, 26, Mint, null, false);
            }
            var guidance = Label(safe, "Scan guidance", "Aim at a textured tabletop and move slowly", 0, 0, 940, 78, 27, Color.white);
            guidance.rectTransform.anchorMin = guidance.rectTransform.anchorMax = new Vector2(0.5f, 0.64f);
            guidance.rectTransform.pivot = new Vector2(0.5f, 1);
            guidance.rectTransform.anchoredPosition = new Vector2(0, -86);
            guidance.alignment = TextAlignmentOptions.Center;
            var hintShadow = guidance.gameObject.AddComponent<Shadow>();
            hintShadow.effectColor = Color.black; hintShadow.effectDistance = new Vector2(1, -2);

            var tray = Box(safe, "Element tray", 28, 0, 1024, 780, Ink);
            var trayRect = tray.rectTransform;
            trayRect.anchorMin = trayRect.anchorMax = Vector2.zero;
            trayRect.pivot = Vector2.zero; trayRect.anchoredPosition = new Vector2(28, 24);
            Box(tray.transform, "Handle", 460, 14, 104, 5, new Color(0.27f, 0.36f, 0.40f));
            Label(tray.transform, "Section caption", "YOUR BUILDING BLOCKS", 32, 40, 800, 28, 21, Mint, FontStyles.Bold);
            Label(tray.transform, "Section title", "Elements", 32, 74, 600, 58, 45, Color.white, FontStyles.Bold);
            var count = Label(tray.transform, "Element count", "02  AVAILABLE", 708, 92, 284, 30, 21, Muted);
            count.alignment = TextAlignmentOptions.Right;
            var hButton = ElementCard(tray.transform, 32, "H", "Hydrogen", "1", Mint, out var hOutline);
            var oButton = ElementCard(tray.transform, 520, "O", "Oxygen", "8", Coral, out var oOutline);
            var divider = Box(tray.transform, "Divider", 32, 334, 960, 1, new Color(0.18f, 0.26f, 0.30f), null, false);
            var disc = Box(tray.transform, "Selected element disc", 32, 363, 116, 116, new Color(0.12f, 0.25f, 0.24f), circle);
            var symbol = Label(disc.transform, "Selected symbol", "H", 0, 0, 116, 116, 62, Mint, FontStyles.Bold);
            symbol.alignment = TextAlignmentOptions.Center;
            var name = Label(tray.transform, "Element name", "Hydrogen", 176, 369, 784, 52, 41, Color.white, FontStyles.Bold);
            var facts = Label(tray.transform, "Element facts", "ATOMIC NO. 1    /    1.008 u", 178, 432, 784, 38, 23, Muted);
            var description = Label(tray.transform, "Element description", "The lightest element. Two hydrogen atoms form H2 gas.", 32, 506, 960, 70, 27, new Color(0.80f, 0.85f, 0.86f));
            var add = Box(tray.transform, "Add atom", 32, 603, 960, 88, Mint);
            var addButton = add.gameObject.AddComponent<Button>();
            addButton.targetGraphic = add; add.raycastTarget = true;
            var addLabel = Label(add.transform, "Add atom label", "+   Add hydrogen atom", 0, 0, 960, 88, 30, Ink, FontStyles.Bold);
            addLabel.alignment = TextAlignmentOptions.Center;
            var feedback = Label(tray.transform, "Feedback", "Atom placement is not available yet.", 32, 707, 960, 55, 22, Muted);
            feedback.alignment = TextAlignmentOptions.Center;
            var selection = canvas.AddComponent<ElementSelectionUI>();
            var h = Element("Hydrogen", "H", 1, "1.008", "The lightest element. Two hydrogen atoms form H<sub>2</sub> gas.", Mint);
            var o = Element("Oxygen", "O", 8, "15.999", "An element essential for respiration. Two oxygen atoms form O<sub>2</sub> gas.", Coral);
            var settings = new SerializedObject(selection);
            Set(settings, "hydrogen", h); Set(settings, "oxygen", o);
            Set(settings, "hydrogenOutline", hOutline); Set(settings, "oxygenOutline", oOutline);
            Set(settings, "symbolDisc", disc); Set(settings, "symbol", symbol);
            Set(settings, "elementName", name); Set(settings, "facts", facts);
            Set(settings, "description", description); Set(settings, "addLabel", addLabel);
            Set(settings, "feedback", feedback); Set(settings, "addBackground", add);
            settings.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(hButton.onClick, selection.SelectHydrogen);
            UnityEventTools.AddPersistentListener(oButton.onClick, selection.SelectOxygen);
            UnityEventTools.AddPersistentListener(addButton.onClick, selection.RequestAtom);
            var scanner = canvas.AddComponent<LabSurfaceScanner>();
            settings = new SerializedObject(scanner);
            Set(settings, "planeManager", planes); Set(settings, "raycastManager", raycasts);
            Set(settings, "aimPoint", aim); Set(settings, "surfaceMarker", marker);
            Set(settings, "status", status); Set(settings, "guidance", guidance); Set(settings, "safeArea", safe);
            settings.ApplyModifiedPropertiesWithoutUndo();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule))
                .GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)
                .Select(s => new EditorBuildSettingsScene(s.path, false))).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Stage 2 interface and focused surface scanner created.");
        }

        private static ElementDefinition Element(string name, string symbol, int number, string mass, string description, Color accent)
        {
            var element = ScriptableObject.CreateInstance<ElementDefinition>();
            element.elementName = name; element.symbol = symbol; element.atomicNumber = number;
            element.atomicMass = mass; element.description = description; element.accent = accent;
            AssetDatabase.CreateAsset(element, Root + "/Elements/" + name + ".asset");
            return element;
        }

        private static Button ElementCard(Transform parent, float x, string symbol, string name, string number, Color accent, out Image outline)
        {
            outline = Box(parent, name + " card", x, 151, 472, 155, new Color(0.20f, 0.28f, 0.33f));
            var inner = Box(outline.transform, "Card fill", 3, 3, 466, 149, new Color(0.065f, 0.11f, 0.14f));
            var button = outline.gameObject.AddComponent<Button>(); button.targetGraphic = inner; inner.raycastTarget = true;
            var colors = button.colors; colors.highlightedColor = new Color(0.85f, 0.95f, 0.96f); button.colors = colors;
            Label(inner.transform, "Atomic number", number, 22, 13, 70, 26, 21, accent);
            Label(inner.transform, "Symbol", symbol, 20, 44, 110, 85, 65, accent, FontStyles.Bold);
            Label(inner.transform, "Name", name, 143, 53, 302, 42, 30, Color.white, FontStyles.Bold);
            Label(inner.transform, "Category", "NONMETAL", 145, 100, 280, 28, 20, Muted);
            return button;
        }

        internal static Image Box(Transform parent, string name, float x, float y, float width, float height, Color color, Sprite sprite = null, bool useRounded = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
            var image = go.GetComponent<Image>(); image.color = color;
            image.sprite = sprite != null ? sprite : (useRounded ? rounded : null);
            image.type = Image.Type.Sliced; image.raycastTarget = false;
            return image;
        }

        internal static TextMeshProUGUI Label(Transform parent, string name, string value, float x, float y, float width, float height, float size, Color color, FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var label = go.GetComponent<TextMeshProUGUI>(); label.rectTransform.SetParent(parent, false);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0, 1);
            label.rectTransform.pivot = new Vector2(0, 1); label.rectTransform.anchoredPosition = new Vector2(x, -y);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.font = font; label.fontSize = size; label.fontStyle = style;
            label.color = color; label.text = value; label.raycastTarget = false;
            return label;
        }

        private static Transform CreateMarker()
        {
            var go = new GameObject("Focused surface indicator", typeof(LineRenderer));
            var line = go.GetComponent<LineRenderer>();
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", Mint);
            AssetDatabase.CreateAsset(material, Root + "/UI/SurfaceIndicator.mat");
            line.sharedMaterial = material; line.useWorldSpace = false;
            line.loop = true; line.widthMultiplier = 0.003f; line.positionCount = 64;
            line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
            for (int i = 0; i < 64; i++)
            {
                float angle = i * Mathf.PI * 2 / 64;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * 0.065f, 0, Mathf.Sin(angle) * 0.065f));
            }
            go.SetActive(false);
            return go.transform;
        }

        private static Sprite MakeSprite(string name, float radius)
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius), 0);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius), 0);
                float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
            texture.Apply();
            var path = Root + "/UI/" + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = Vector4.one * radius;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        [MenuItem("AR ChemLab/Stage 2/Refresh UI Sprites")]
        public static void RefreshUISprites()
        {
            rounded = MakeSprite("RoundedPanel", 24);
            circle = MakeSprite("Disc", 48);
            var canvas = GameObject.Find("ChemLab UI");
            foreach (var image in canvas.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "Target corner" || image.name == "Divider") continue;
                image.sprite = image.name == "Brand disc" || image.name == "Selected element disc" ? circle : rounded;
                EditorUtility.SetDirty(image);
            }
            EditorSceneManager.MarkSceneDirty(canvas.scene);
            EditorSceneManager.SaveScene(canvas.scene);
        }

        private static void Set(SerializedObject target, string name, UnityEngine.Object value)
            => target.FindProperty(name).objectReferenceValue = value;

        // Append can duplicate Unity's symbol phases and overwrite declared script inputs.
        // Preserve existing input declarations; do not change target security settings here.
        private static void PreserveSymbolBuildSteps(string path, string previous)
        {
            string updated = File.ReadAllText(path);
            foreach (string guid in new[] { "6E1E4F1B8F1F395756E8C231", "D4BF5B853AEA9FBFC39E33E9" })
            {
                string pattern = @"(\n\t\t" + guid + @" /\*.*?\*/ = \{.*?inputPaths = \()(.*?)(\n\t\t\t\);)";
                var oldInputs = Regex.Match(previous, pattern, RegexOptions.Singleline);
                if (oldInputs.Success)
                    updated = Regex.Replace(updated, pattern, m => m.Groups[1].Value + oldInputs.Groups[2].Value + m.Groups[3].Value, RegexOptions.Singleline);
            }
            updated = Regex.Replace(updated, @"(buildPhases = \()(.*?)(\n\t\t\t\);)", m =>
            {
                var seen = new HashSet<string>();
                var lines = m.Groups[2].Value.Split('\n');
                return m.Groups[1].Value + string.Join("\n", lines.Where(line =>
                {
                    var id = Regex.Match(line, @"[A-F0-9]{24}");
                    return !id.Success || seen.Add(id.Value);
                })) + m.Groups[3].Value;
            }, RegexOptions.Singleline);
            File.WriteAllText(path, updated);
        }

        [MenuItem("AR ChemLab/Stage 2/Configure iOS Tracking")]
        public static void ConfigureTracking()
        {
            var settings = Unity.AppUI.Core.AppUI.settings;
            settings.editorOnly = true;
            if (!EditorUtility.IsPersistent(settings))
                AssetDatabase.CreateAsset(settings, Root + "/UI/AppUIEditorSettings.asset");
            EditorBuildSettings.AddConfigObject("com.unity.dt.app-ui", settings, true);
            EditorUtility.SetDirty(settings);
            var target = UnityEditor.Build.NamedBuildTarget.iOS;
            var defines = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(x => !string.IsNullOrEmpty(x)).ToList();
            if (!defines.Contains("APP_UI_EDITOR_ONLY")) defines.Add("APP_UI_EDITOR_ONLY");
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
            var driver = Camera.main.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            var state = new UnityEngine.InputSystem.InputAction("Tracking State", binding: "<HandheldARInputDevice>/trackingState", expectedControlType: "Integer");
            state.AddBinding("<XRHMD>/trackingState");
            driver.trackingStateInput = new UnityEngine.InputSystem.InputActionProperty(state);
            EditorUtility.SetDirty(driver);
            EditorSceneManager.MarkSceneDirty(driver.gameObject.scene);
            EditorSceneManager.SaveScene(driver.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] AR camera tracking state configured; unused App UI excluded from iOS runtime.");
        }

        [MenuItem("AR ChemLab/Stage 2/Update Existing iOS Project")]
        public static void BuildIOS()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS || EditorApplication.isCompiling)
                throw new InvalidOperationException("Switch to iOS and wait for compilation first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Environment.SetEnvironmentVariable("DEVELOPER_DIR", "/Applications/Xcode.app/Contents/Developer");
            const string projectPath = "Builds/Stage1-iOS/Unity-iPhone.xcodeproj/project.pbxproj";
            string previousProject = File.ReadAllText(projectPath);
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, target = BuildTarget.iOS,
                locationPathName = "Builds/Stage1-iOS",
                options = BuildOptions.Development | BuildOptions.AcceptExternalModificationsToPlayer
            });
            if (result.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Stage 2 iOS export failed. Read Console.");
            PreserveSymbolBuildSteps(projectPath, previousProject);
            Debug.Log("[AR ChemLab] Stage 2 iOS export succeeded.");
        }
    }
}
