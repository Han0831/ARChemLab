using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ARChemLab.Editor
{
    // Stage 7: the reaction-conditions library. Condition data, a Conditions tab in the tray whose tools are
    // dragged onto the bench, the observations checklist, sound, and the result card's observations line.
    public static class Stage7Setup
    {
        private const string ChemistryFolder = "Assets/ARChemLab/Chemistry";
        private const string ConditionFolder = ChemistryFolder + "/Conditions";

        [MenuItem("AR ChemLab/Stage 7/Add Conditions Library")]
        public static void AddConditionsLibrary()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            Directory.CreateDirectory(ConditionFolder);

            var ignite = Condition("Ignite", "ignite", "Spark generator", ConditionTool.SparkGenerator, true,
                "A spark gives the energy to start the reaction. Once started, it gives out lots of heat by itself.",
                "Press the spark generator button", "Press to spark");
            var heat = Condition("Heat", "heat", "Alcohol lamp", ConditionTool.AlcoholLamp, false, "");
            var electricity = Condition("Electricity", "electricity", "Power supply", ConditionTool.PowerSupply, true,
                "A direct current through the water gives the energy to split its molecules.",
                "Switch on the power supply", "Switch on");
            var catalyst = Condition("Catalyst", "catalyst", "Catalyst dropper", ConditionTool.CatalystDropper, false, "");
            var light = Condition("Light", "light", "Lamp", ConditionTool.Lamp, false, "");
            var library = new[] { ignite, heat, electricity, catalyst, light };

            var water = Experiment("01", ignite);
            water.observations = new[]
            {
                new Observation { text = "Loud pop", moment = ObservationMoment.Ignition },
                new Observation { text = "Flash and heat", moment = ObservationMoment.Ignition },
                new Observation { text = "Droplets on the glass", moment = ObservationMoment.Condensation },
            };
            Experiment("02", electricity);
            Experiment("03", ignite);
            Experiment("04", ignite);

            var canvas = GameObject.Find("ChemLab UI") ?? throw new InvalidOperationException("Missing ChemLab UI.");
            var safe = canvas.transform.Find("Safe Area");
            var atoms = UnityEngine.Object.FindFirstObjectByType<LabAtoms>(FindObjectsInactive.Include);
            var bench = UnityEngine.Object.FindFirstObjectByType<LabBench>(FindObjectsInactive.Include);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            var conditions = UnityEngine.Object.FindFirstObjectByType<LabConditions>(FindObjectsInactive.Include);
            if (conditions == null)
                conditions = new GameObject("Lab Conditions").AddComponent<LabConditions>();
            if (conditions.GetComponent<LabAudio>() == null)
                conditions.gameObject.AddComponent<LabAudio>();
            Set(conditions, ("bench", bench), ("atoms", atoms),
                ("headerEquation", safe.Find("Experiment brief/Equation").GetComponent<EquationView>()),
                ("toolBody", Stage3Setup.Lit("ToolBody", new Color(0.2f, 0.22f, 0.24f))),
                ("toolButton", Stage3Setup.Lit("IgniterButton", new Color(0.88f, 0.16f, 0.13f))),
                ("wire", Stage3Setup.Unlit("Wire", Color.white, false, 2000)),
                ("font", font));
            Set(atoms, ("conditions", conditions));

            Stage2Setup.LoadStyle();
            var tabs = BuildConditionsTab(safe.Find("Element tray"), library, conditions, atoms);
            Set(canvas.GetComponent<ElementSelectionUI>(), ("tabs", tabs));
            var observations = BuildObservationsCard(canvas, safe, atoms);
            BuildResultObservations(canvas, safe.Find("Reaction result"), observations);
            BuildSoundToggle(safe.Find("Experiment brief"));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Conditions library, observations and sound added.");
        }

        private static TrayTabs BuildConditionsTab(Transform tray, ConditionDefinition[] library, LabConditions conditions, LabAtoms atoms)
        {
            var mint = Stage2Setup.Mint;
            var muted = Stage2Setup.Muted;
            foreach (var name in new[] { "Conditions tab", "Conditions page" })
            {
                var old = tray.Find(name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            var elementsTab = tray.Find("Section title").GetComponent<TMP_Text>();
            elementsTab.rectTransform.sizeDelta = new Vector2(250, elementsTab.rectTransform.sizeDelta.y);
            var conditionsTab = Stage2Setup.Label(tray, "Conditions tab", "Conditions", 300, 74, 320, 58, 45, muted, FontStyles.Bold);
            var page = Stage2Setup.Box(tray, "Conditions page", 0, 140, 1024, 640, new Color(Stage2Setup.Ink.r, Stage2Setup.Ink.g, Stage2Setup.Ink.b, 1f));
            page.raycastTarget = true;

            for (int i = 0; i < library.Length; i++)
            {
                var condition = library[i];
                bool open = condition.available;
                float x = i % 2 == 0 ? 32 : 520, y = 12 + (i / 2) * 168;
                var outline = Stage2Setup.Box(page.transform, condition.displayName + " card", x, y, 472, 150,
                    open ? new Color(1f, 0.6f, 0.32f) : new Color(0.2f, 0.28f, 0.33f));
                var fill = Stage2Setup.Box(outline.transform, "Card fill", 3, 3, 466, 144, new Color(0.065f, 0.11f, 0.14f));
                fill.raycastTarget = true;
                Stage2Setup.Label(fill.transform, "Name", condition.displayName, 24, 22, 300, 46, 36, open ? Color.white : new Color(0.75f, 0.8f, 0.82f), FontStyles.Bold);
                Stage2Setup.Label(fill.transform, "Tool", condition.toolName, 24, 76, 420, 34, 25, muted);
                var pill = Stage2Setup.Box(fill.transform, "Status", 268, 22, 180, 40, open ? new Color(0.3f, 0.13f, 0.07f) : new Color(0.13f, 0.19f, 0.23f));
                var status = Stage2Setup.Label(pill.transform, "Label", open ? "DRAG TO BENCH" : "COMING SOON", 0, 0, 180, 40, 17,
                    open ? new Color(1f, 0.6f, 0.32f) : muted, FontStyles.Bold);
                status.alignment = TextAlignmentOptions.Center;
                var card = outline.gameObject.AddComponent<ConditionCard>();
                Set(card, ("condition", condition), ("library", conditions), ("atoms", atoms));
            }
            var hint = Stage2Setup.Label(page.transform, "Hint", "Drag a tool out of the tray and drop it next to the reaction vessel.",
                520, 380, 472, 120, 24, muted);
            hint.textWrappingMode = TextWrappingModes.Normal;

            var tabs = tray.GetComponent<TrayTabs>() ?? tray.gameObject.AddComponent<TrayTabs>();
            Set(tabs, ("conditionsPage", page.gameObject), ("elementsTab", elementsTab), ("conditionsTab", conditionsTab),
                ("countLabel", tray.Find("Element count").GetComponent<TMP_Text>()), ("atoms", atoms));
            TabButton(elementsTab, tabs.ShowElements);
            TabButton(conditionsTab, tabs.ShowConditions);
            return tabs;
        }

        private static void TabButton(TMP_Text label, UnityEngine.Events.UnityAction action)
        {
            label.raycastTarget = true;
            var button = label.GetComponent<Button>() ?? label.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            button.transition = Selectable.Transition.None;
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
            UnityEventTools.AddPersistentListener(button.onClick, action);
        }

        // One line under the experiment brief: OBSERVATIONS  o Loud pop  o Flash and heat  o Droplets on the glass
        private static ObservationsUI BuildObservationsCard(GameObject canvas, Transform safe, LabAtoms atoms)
        {
            var old = safe.Find("Observations");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var card = Stage2Setup.Box(safe, "Observations", 28, 300, 1024, 66, new Color(0.035f, 0.065f, 0.095f, 0.88f));
            card.transform.SetSiblingIndex(safe.Find("Element tray").GetSiblingIndex());
            var title = Stage2Setup.Label(card.transform, "Title", "OBSERVATIONS", 24, 0, 210, 66, 20, Stage2Setup.Mint, FontStyles.Bold);
            title.alignment = TextAlignmentOptions.MidlineLeft;
            var list = Stage2Setup.Label(card.transform, "List", "", 236, 0, 780, 66, 24, Color.white);
            list.alignment = TextAlignmentOptions.MidlineLeft;
            var ui = canvas.GetComponent<ObservationsUI>() ?? canvas.AddComponent<ObservationsUI>();
            Set(ui, ("card", card.gameObject), ("list", list), ("atoms", atoms));
            return ui;
        }

        private static void BuildResultObservations(GameObject canvas, Transform result, ObservationsUI observations)
        {
            var old = result.Find("Observed");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var observed = Stage2Setup.Label(result, "Observed", "", 32, 384, 960, 40, 23, Color.white);
            var conclusion = result.Find("Conclusion").GetComponent<TMP_Text>();
            conclusion.rectTransform.anchoredPosition = new Vector2(32, -436);
            conclusion.rectTransform.sizeDelta = new Vector2(960, 166);
            conclusion.fontSize = 25;
            Set(canvas.GetComponent<ReactionResultUI>(), ("observed", observed), ("observations", observations));
        }

        private static void BuildSoundToggle(Transform brief)
        {
            var old = brief.Find("Sound toggle");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var pill = Stage2Setup.Box(brief, "Sound toggle", 806, 34, 194, 48, new Color(0.09f, 0.15f, 0.18f));
            pill.raycastTarget = true;
            var label = Stage2Setup.Label(pill.transform, "Label", "SOUND ON", 0, 0, 194, 48, 19, Stage2Setup.Mint, FontStyles.Bold);
            label.alignment = TextAlignmentOptions.Center;
            var toggle = pill.gameObject.AddComponent<SoundToggle>();
            Set(toggle, ("label", label));
            var button = pill.gameObject.AddComponent<Button>();
            button.targetGraphic = pill;
            UnityEventTools.AddPersistentListener(button.onClick, toggle.Toggle);
            var equation = brief.Find("Equation") as RectTransform;
            equation.sizeDelta = new Vector2(760, equation.sizeDelta.y);
        }

        private static ConditionDefinition Condition(string name, string arrow, string tool, ConditionTool kind, bool available, string note,
            string actionPrompt = "", string toolHint = "")
        {
            string path = ConditionFolder + "/" + name + ".asset";
            var condition = AssetDatabase.LoadAssetAtPath<ConditionDefinition>(path);
            if (condition == null)
            {
                condition = ScriptableObject.CreateInstance<ConditionDefinition>();
                AssetDatabase.CreateAsset(condition, path);
            }
            condition.displayName = name; condition.arrowLabel = arrow; condition.toolName = tool;
            condition.tool = kind; condition.available = available; condition.note = note;
            condition.actionPrompt = actionPrompt; condition.toolHint = toolHint;
            EditorUtility.SetDirty(condition);
            return condition;
        }

        private static ExperimentDefinition Experiment(string number, ConditionDefinition condition)
        {
            var experiment = AssetDatabase.LoadAssetAtPath<ExperimentDefinition>($"{ChemistryFolder}/Experiment {number}.asset");
            experiment.requiredCondition = condition;
            EditorUtility.SetDirty(experiment);
            return experiment;
        }

        private static void Set(UnityEngine.Object target, params (string name, UnityEngine.Object value)[] fields)
        {
            var settings = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var property = settings.FindProperty(name) ?? throw new InvalidOperationException($"{target.GetType().Name} has no field {name}");
                property.objectReferenceValue = value;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
