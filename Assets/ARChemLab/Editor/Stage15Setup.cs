using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace ARChemLab.Editor
{
    // Stage 15: the warm redesign. Nunito type, cream glass panels, butter highlights and orange actions; a top
    // bar (back, experiment title, sound), an equation pill and a status pill over the camera; a tabbed tray in
    // the same style. The old experiment list goes: the new pages (Home, the reaction carousel, lab partners,
    // score and previous scores) are built at run time by AppScreens, and ScoreKeeper scores each run.
    public static class Stage15Setup
    {
        private const string Root = "Assets/ARChemLab";
        private const string FontFolder = Root + "/Fonts";

        [MenuItem("AR ChemLab/Stage 15/Apply Warm Redesign")]
        public static void ApplyWarmRedesign()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            Stage2Setup.LoadStyle();
            var font = Fonts();
            var rounded = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/UI/RoundedPanel.png");
            var disc = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/UI/Disc.png");

            var canvas = GameObject.Find("ChemLab UI");
            var safeArea = canvas.transform.Find("Safe Area");
            var safe = safeArea.Find("Lab column") ?? safeArea;
            var flow = canvas.GetComponent<ExperimentFlow>();
            var atoms = UnityEngine.Object.FindFirstObjectByType<LabAtoms>(FindObjectsInactive.Include);
            var shared = canvas.GetComponent<SharedLab>();
            var result = canvas.GetComponent<ReactionResultUI>();

            Experiments(out var experiments);
            TopBar(safe, flow, rounded);
            Overlays(safe);
            Tray(safe, rounded);
            ResultCard(safe);

            // The old experiment list is replaced by the carousel page.
            var oldChooser = safe.Find("Experiment chooser");
            if (oldChooser != null) UnityEngine.Object.DestroyImmediate(oldChooser.gameObject);
            var flowSettings = new SerializedObject(flow);
            flowSettings.FindProperty("chooser").objectReferenceValue = null;
            flowSettings.FindProperty("chooserNote").objectReferenceValue = null;
            flowSettings.ApplyModifiedPropertiesWithoutUndo();

            var scores = canvas.GetComponent<ScoreKeeper>() ?? canvas.AddComponent<ScoreKeeper>();
            var scoreSettings = new SerializedObject(scores);
            scoreSettings.FindProperty("atoms").objectReferenceValue = atoms;
            scoreSettings.FindProperty("shared").objectReferenceValue = shared;
            scoreSettings.ApplyModifiedPropertiesWithoutUndo();

            var screens = canvas.GetComponent<AppScreens>() ?? canvas.AddComponent<AppScreens>();
            var screenSettings = new SerializedObject(screens);
            screenSettings.FindProperty("safeArea").objectReferenceValue = safeArea;
            screenSettings.FindProperty("font").objectReferenceValue = font;
            screenSettings.FindProperty("rounded").objectReferenceValue = rounded;
            screenSettings.FindProperty("disc").objectReferenceValue = disc;
            var list = screenSettings.FindProperty("experiments");
            list.arraySize = experiments.Length;
            for (int i = 0; i < experiments.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = experiments[i];
            screenSettings.FindProperty("flow").objectReferenceValue = flow;
            screenSettings.FindProperty("atoms").objectReferenceValue = atoms;
            screenSettings.FindProperty("shared").objectReferenceValue = shared;
            screenSettings.FindProperty("scores").objectReferenceValue = scores;
            screenSettings.FindProperty("result").objectReferenceValue = result;
            screenSettings.ApplyModifiedPropertiesWithoutUndo();

            // "See score" on the result card opens the score page.
            var scoreButton = safe.Find("Reaction result/Experiments button").GetComponent<Button>();
            while (scoreButton.onClick.GetPersistentEventCount() > 0)
                UnityEventTools.RemovePersistentListener(scoreButton.onClick, 0);
            UnityEventTools.AddPersistentListener(scoreButton.onClick, screens.ShowResults);

            // Every label on the canvas in Nunito; the panels that build their own text use it too.
            foreach (var label in canvas.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                label.font = font;
                EditorUtility.SetDirty(label);
            }
            foreach (var component in new Component[] { canvas.GetComponent<ElementSelectionUI>(), canvas.GetComponent<StepGuide>() })
            {
                var settings = new SerializedObject(component);
                settings.FindProperty("font").objectReferenceValue = font;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Warm redesign applied: new pages, top bar, tray and scoring.");
        }

        // ---- Tablets ---------------------------------------------------------------------------------------------

        // The lab's panels move into a 1080-wide column centred in the safe area, and ScreenFit sizes the canvas
        // by height on wide screens, so an iPad shows the phone layout centred with the camera view around it.
        [MenuItem("AR ChemLab/Stage 15/Adapt To Tablets")]
        public static void AdaptToTablets()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            var canvas = GameObject.Find("ChemLab UI");
            var safe = canvas.transform.Find("Safe Area");
            var column = safe.Find("Lab column") as RectTransform;
            if (column == null)
            {
                column = new GameObject("Lab column", typeof(RectTransform)).GetComponent<RectTransform>();
                column.SetParent(safe, false);
                column.SetAsFirstSibling();
                var children = new System.Collections.Generic.List<Transform>();
                foreach (Transform child in safe)
                    if (child != column) children.Add(child);
                foreach (var child in children)
                    child.SetParent(column, false);
            }
            column.anchorMin = new Vector2(0.5f, 0f);
            column.anchorMax = new Vector2(0.5f, 1f);
            column.pivot = new Vector2(0.5f, 0.5f);
            column.sizeDelta = new Vector2(1080f, 0f);
            column.anchoredPosition = Vector2.zero;
            if (canvas.GetComponent<ScreenFit>() == null) canvas.AddComponent<ScreenFit>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[AR ChemLab] Lab panels centred in a column; the canvas fits tablets by height.");
        }

        // ---- Fonts ---------------------------------------------------------------------------------------------

        // Nunito SemiBold for text, with ExtraBold standing in for bold; LiberationSans fills any missing symbol.
        internal static TMP_FontAsset Fonts()
        {
            var bold = FontAsset("Nunito-ExtraBold");
            var regular = FontAsset("Nunito-SemiBold");
            var table = regular.fontWeightTable;
            table[7].regularTypeface = bold;
            table[8].regularTypeface = bold;
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            foreach (var asset in new[] { regular, bold })
            {
                asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
            return regular;
        }

        private static TMP_FontAsset FontAsset(string name)
        {
            string path = $"{FontFolder}/{name} SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/{name}.ttf")
                ?? throw new InvalidOperationException("Missing font: " + name);
            var asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = name + " SDF";
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTextures[0].name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            // Common characters ready in the atlas; anything else is added when first shown.
            asset.TryAddCharacters(" !\"#%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[]_abcdefghijklmnopqrstuvwxyz{|}~·×→←−–—…’", out _);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        // ---- Experiments: carousel text and par times --------------------------------------------------------

        private static void Experiments(out ExperimentDefinition[] list)
        {
            var info = new[]
            {
                ("01", "Combine hydrogen and oxygen atoms into molecules, then bring in a spark to make water.", 120f),
                ("02", "Pour water into the cell and switch on the current: it splits into hydrogen and oxygen.", 120f),
                ("03", "Weigh an iron nail in blue copper sulfate solution before and after it reacts.", 150f),
                ("04", "Add acid drop by drop to a base with indicator, and stop the moment the pink is gone.", 180f),
                ("05", "Pour a catalyst into hydrogen peroxide and soap, and a column of foam bursts out.", 150f),
            };
            list = info.Select(e =>
            {
                var experiment = AssetDatabase.LoadAssetAtPath<ExperimentDefinition>($"{Root}/Chemistry/Experiment {e.Item1}.asset");
                if (experiment == null) return null; // 05 exists once Stage 16 has run
                experiment.blurb = e.Item2;
                experiment.parSeconds = e.Item3;
                EditorUtility.SetDirty(experiment);
                return experiment;
            }).Where(e => e != null).ToArray();
            AssetDatabase.SaveAssets();
        }

        // ---- The top of the lab screen --------------------------------------------------------------------------

        // Back · experiment title · sound on the first row; the equation and the tracking status below; a shared
        // table adds its line and the Control button on a third row.
        private static void TopBar(Transform safe, ExperimentFlow flow, Sprite rounded)
        {
            var header = safe.Find("Header");
            var brief = safe.Find("Experiment brief");
            foreach (var name in new[] { "Brand disc", "Brand symbol", "Brand" })
            {
                var old = header.Find(name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            Clear(header.GetComponent<Image>());
            Clear(brief.GetComponent<Image>());
            Place(header, 0, 0, 1080, 300);
            Place(brief, 0, 0, 1080, 300);

            var back = Find(brief, "Back button") ?? Stage2Setup.Box(brief, "Back button", 0, 0, 0, 0, LabTheme.Glass).transform;
            Place(back, 28, 24, 96, 96);
            Glass(back.GetComponent<Image>(), 48f);
            var backButton = back.GetComponent<Button>() ?? back.gameObject.AddComponent<Button>();
            back.GetComponent<Image>().raycastTarget = true;
            backButton.targetGraphic = back.GetComponent<Image>();
            while (backButton.onClick.GetPersistentEventCount() > 0)
                UnityEventTools.RemovePersistentListener(backButton.onClick, 0);
            UnityEventTools.AddPersistentListener(backButton.onClick, flow.BackToChooser);
            var arrow = Find(back, "Label")?.GetComponent<TextMeshProUGUI>()
                ?? Stage2Setup.Label(back, "Label", "←", 0, 0, 96, 96, 44, LabTheme.Ink, FontStyles.Bold);
            Fill(arrow, 44, LabTheme.Ink, FontStyles.Bold);
            arrow.alignment = TextAlignmentOptions.Center;
            Place(arrow.transform, 0, 0, 96, 96);

            var titlePill = Find(brief, "Title pill") ?? Stage2Setup.Box(brief, "Title pill", 0, 0, 0, 0, LabTheme.Glass).transform;
            Place(titlePill, 140, 24, 796, 96);
            Glass(titlePill.GetComponent<Image>(), 48f);
            var eyebrow = brief.Find("Eyebrow") ?? titlePill.Find("Eyebrow");
            eyebrow.SetParent(titlePill, false);
            Place(eyebrow, 24, 0, 748, 96);
            var title = eyebrow.GetComponent<TextMeshProUGUI>();
            Fill(title, 36, LabTheme.Ink, FontStyles.Bold);
            title.text = "Choose a reaction";
            title.alignment = TextAlignmentOptions.Center;
            title.enableAutoSizing = true;
            title.fontSizeMin = 22;
            title.fontSizeMax = 36;

            var sound = brief.Find("Sound toggle");
            Place(sound, 952, 24, 100, 96);
            Glass(sound.GetComponent<Image>(), 48f);
            Fill(sound.Find("Label").GetComponent<TextMeshProUGUI>(), 22, LabTheme.Ink, FontStyles.Bold);
            Place(sound.Find("Label"), 0, 0, 100, 96);

            var equationPill = Find(brief, "Equation pill") ?? Stage2Setup.Box(brief, "Equation pill", 0, 0, 0, 0, LabTheme.Glass).transform;
            Place(equationPill, 28, 136, 656, 76);
            Glass(equationPill.GetComponent<Image>(), 38f);
            var equation = brief.Find("Equation") ?? equationPill.Find("Equation");
            equation.SetParent(equationPill, false);
            Place(equation, 22, 12, 612, 52);
            Fill(equation.GetComponent<TextMeshProUGUI>(), 30, LabTheme.Ink, FontStyles.Bold);

            var badge = header.Find("Tracking badge");
            Place(badge, 700, 136, 352, 76);
            Glass(badge.GetComponent<Image>(), 38f);
            var status = badge.Find("Tracking status");
            Place(status, 12, 0, 328, 76);
            var statusText = status.GetComponent<TextMeshProUGUI>();
            Fill(statusText, 24, LabTheme.OrangeText, FontStyles.Bold);
            statusText.alignment = TextAlignmentOptions.Center;

            var tagline = header.Find("Tagline").GetComponent<TextMeshProUGUI>();
            Place(tagline.transform, 40, 226, 640, 56);
            Fill(tagline, 24, LabTheme.Ink, FontStyles.Bold);
            tagline.text = "";
            tagline.textWrappingMode = TextWrappingModes.Normal;
            var shadow = tagline.GetComponent<Shadow>() ?? tagline.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(1f, 1f, 1f, 0.6f);
            shadow.effectDistance = new Vector2(1f, -1f);

            var control = header.Find("Control");
            control.SetParent(header, false);
            Place(control, 700, 226, 352, 64);
            var controlImage = control.GetComponent<Image>();
            controlImage.color = LabTheme.Orange;
            Round(controlImage, 32f);
            Fill(control.Find("Label").GetComponent<TextMeshProUGUI>(), 24, Color.white, FontStyles.Bold);
            Place(control.Find("Label"), 0, 0, 352, 64);
        }

        // ---- Step bar, observations, scanner marks -------------------------------------------------------------

        private static void Overlays(Transform safe)
        {
            var bar = safe.Find("Step bar");
            Place(bar, 28, 300, 1024, 78);
            Glass(bar.GetComponent<Image>(), 39f);
            Fill(bar.Find("Step").GetComponent<TextMeshProUGUI>(), 24, LabTheme.OrangeText, FontStyles.Bold);
            Fill(bar.Find("Instruction").GetComponent<TextMeshProUGUI>(), 27, LabTheme.Ink, FontStyles.Bold);

            var observations = safe.Find("Observations");
            Glass(observations.GetComponent<Image>(), 33f);
            Fill(observations.Find("Title").GetComponent<TextMeshProUGUI>(), 20, LabTheme.OrangeText, FontStyles.Bold);
            Fill(observations.Find("List").GetComponent<TextMeshProUGUI>(), 24, LabTheme.Ink, FontStyles.Bold);

            foreach (var corner in safe.Find("Surface Target").GetComponentsInChildren<Image>(true))
            {
                corner.color = LabTheme.Butter;
                EditorUtility.SetDirty(corner);
            }
        }

        // ---- The tray --------------------------------------------------------------------------------------------

        private static void Tray(Transform safe, Sprite rounded)
        {
            var tray = safe.Find("Element tray");
            Glass(tray.GetComponent<Image>(), 56f);
            foreach (var name in new[] { "Handle", "Section caption", "Element count" })
                tray.Find(name).gameObject.SetActive(false);

            var well = Find(tray, "Tab well") ?? Stage2Setup.Box(tray, "Tab well", 0, 0, 0, 0, LabTheme.Well).transform;
            Place(well, 32, 26, 960, 88);
            var wellImage = well.GetComponent<Image>();
            wellImage.color = LabTheme.Well;
            Round(wellImage, 44f);
            well.SetSiblingIndex(1);
            var highlight = Find(tray, "Tab highlight") ?? Stage2Setup.Box(tray, "Tab highlight", 0, 0, 0, 0, LabTheme.Butter).transform;
            highlight.SetSiblingIndex(2);
            var highlightImage = highlight.GetComponent<Image>();
            highlightImage.color = LabTheme.Butter;
            Round(highlightImage, 38f);
            Border(highlightImage, LabTheme.Alpha(LabTheme.Orange, 0.55f));

            string[] tabs = { "Section title", "Substances tab", "Conditions tab" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var tab = tray.Find(tabs[i]);
                tab.SetSiblingIndex(3 + i);
                Place(tab, 38 + i * 318, 32, 312, 76);
                var label = tab.GetComponent<TextMeshProUGUI>();
                Fill(label, 30, i == 0 ? LabTheme.Ink : LabTheme.Muted, FontStyles.Bold);
                label.alignment = TextAlignmentOptions.Center;
                var dot = tab.Find("Needed dot");
                if (dot != null)
                {
                    Place(dot, 258, 16, 14, 14);
                    dot.GetComponent<Image>().color = LabTheme.Orange;
                }
            }
            Place(highlight, 38, 32, 312, 76);
            var trayTabs = tray.GetComponent<TrayTabs>();
            var settings = new SerializedObject(trayTabs);
            settings.FindProperty("tabHighlight").objectReferenceValue = highlight;
            settings.ApplyModifiedPropertiesWithoutUndo();

            Place(tray.Find("Library"), 32, 136, 960, 186);

            var details = tray.Find("Shared details");
            details.Find("Divider").GetComponent<Image>().color = LabTheme.Line;
            Fill(details.Find("Selected element disc/Selected symbol").GetComponent<TextMeshProUGUI>(), 62, LabTheme.Ink, FontStyles.Bold);
            details.Find("Selected element disc").GetComponent<Image>().color = LabTheme.Butter;
            Fill(details.Find("Element name").GetComponent<TextMeshProUGUI>(), 41, LabTheme.Ink, FontStyles.Bold);
            Fill(details.Find("Element facts").GetComponent<TextMeshProUGUI>(), 23, LabTheme.Muted, FontStyles.Bold);
            Fill(details.Find("Element description").GetComponent<TextMeshProUGUI>(), 27, LabTheme.Ink, FontStyles.Normal);
            var add = details.Find("Add atom").GetComponent<Image>();
            add.color = LabTheme.Orange;
            Round(add, 44f);
            Fill(details.Find("Add atom/Add atom label").GetComponent<TextMeshProUGUI>(), 32, Color.white, FontStyles.Bold);
            Fill(details.Find("Feedback").GetComponent<TextMeshProUGUI>(), 23, LabTheme.Muted, FontStyles.Normal);

            var conditions = tray.Find("Conditions page");
            Clear(conditions.GetComponent<Image>());
            foreach (var card in conditions.GetComponentsInChildren<ConditionCard>(true))
            {
                var outline = card.GetComponent<Image>();
                outline.color = LabTheme.Line;
                Round(outline, 30f);
                var fill = card.transform.Find("Card fill").GetComponent<Image>();
                fill.color = LabTheme.Card;
                Round(fill, 28f);
                Fill(card.transform.Find("Card fill/Name").GetComponent<TextMeshProUGUI>(), 24, LabTheme.Ink, FontStyles.Bold);
                Fill(card.transform.Find("Card fill/Tool").GetComponent<TextMeshProUGUI>(), 18, LabTheme.Muted, FontStyles.Normal);
                var chip = card.transform.Find("Card fill/Status").GetComponent<Image>();
                var chipLabel = card.transform.Find("Card fill/Status/Label").GetComponent<TextMeshProUGUI>();
                bool ready = chipLabel.text != "SOON";
                chip.color = ready ? LabTheme.Butter : LabTheme.Off;
                Round(chip, 13f);
                Fill(chipLabel, 17, ready ? LabTheme.Ink : LabTheme.Muted, FontStyles.Bold);
                EditorUtility.SetDirty(card.gameObject);
            }
            Fill(conditions.Find("Hint").GetComponent<TextMeshProUGUI>(), 28, LabTheme.Muted, FontStyles.Normal);
        }

        // ---- The result card -------------------------------------------------------------------------------------

        private static void ResultCard(Transform safe)
        {
            var card = safe.Find("Reaction result");
            Glass(card.GetComponent<Image>(), 56f);
            card.GetComponent<Image>().color = LabTheme.Cream;
            card.Find("Handle").gameObject.SetActive(false);
            Fill(card.Find("Caption").GetComponent<TextMeshProUGUI>(), 22, LabTheme.OrangeText, FontStyles.Bold);
            Fill(card.Find("Equation").GetComponent<TextMeshProUGUI>(), 44, LabTheme.Ink, FontStyles.Bold);
            card.Find("Divider").GetComponent<Image>().color = LabTheme.Line;
            Fill(card.Find("Count caption").GetComponent<TextMeshProUGUI>(), 21, LabTheme.OrangeText, FontStyles.Bold);
            Fill(card.Find("Atom table").GetComponent<TextMeshProUGUI>(), 30, LabTheme.Ink, FontStyles.Bold);
            Fill(card.Find("Conclusion").GetComponent<TextMeshProUGUI>(), 25, LabTheme.Ink, FontStyles.Normal);
            Fill(card.Find("Observed").GetComponent<TextMeshProUGUI>(), 23, LabTheme.Ink, FontStyles.Normal);
            var tag = card.Find("Condition tag").GetComponent<Image>();
            tag.color = LabTheme.Butter;
            Round(tag, 23f);
            Fill(card.Find("Condition tag/Label").GetComponent<TextMeshProUGUI>(), 19, LabTheme.Ink, FontStyles.Bold);

            var again = card.Find("Try again button").GetComponent<Image>();
            again.color = LabTheme.Card;
            Round(again, 46f);
            Border(again, LabTheme.Line);
            Fill(card.Find("Try again button/Label").GetComponent<TextMeshProUGUI>(), 30, LabTheme.Ink, FontStyles.Bold);
            var score = card.Find("Experiments button").GetComponent<Image>();
            score.color = LabTheme.Orange;
            Round(score, 46f);
            var scoreLabel = card.Find("Experiments button/Label").GetComponent<TextMeshProUGUI>();
            Fill(scoreLabel, 30, Color.white, FontStyles.Bold);
            scoreLabel.text = "See your score";
        }

        // ---- Helpers ---------------------------------------------------------------------------------------------

        private static Transform Find(Transform parent, string name) => parent.Find(name);

        private static void Place(Transform transform, float x, float y, float width, float height)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            EditorUtility.SetDirty(rect);
        }

        private static void Clear(Image image)
        {
            if (image == null) return;
            image.color = Color.clear;
            image.raycastTarget = false;
            EditorUtility.SetDirty(image);
        }

        // A cream glass panel with a thin warm border and the given corner radius.
        private static void Glass(Image image, float radius)
        {
            image.color = LabTheme.Glass;
            Round(image, radius);
            Border(image, LabTheme.Alpha(LabTheme.Line, 0.9f));
        }

        private static void Round(Image image, float radius)
        {
            if (image.sprite == null) image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/UI/RoundedPanel.png");
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = image.sprite.border.x / Mathf.Max(1f, radius);
            EditorUtility.SetDirty(image);
        }

        private static void Border(Image image, Color colour)
        {
            var outline = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
            outline.effectColor = colour;
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            EditorUtility.SetDirty(outline);
        }

        private static void Fill(TextMeshProUGUI label, float size, Color colour, FontStyles style)
        {
            label.fontSize = size;
            label.color = colour;
            label.fontStyle = style;
            EditorUtility.SetDirty(label);
        }
    }
}
