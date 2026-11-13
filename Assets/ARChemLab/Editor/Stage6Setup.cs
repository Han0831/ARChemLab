using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 6: make the reaction condition stand out. Every equation shows its condition above the arrow,
    // the bell jar gets a spark igniter the learner presses, and the result card names the condition.
    public static class Stage6Setup
    {
        private const string ChemistryFolder = "Assets/ARChemLab/Chemistry";

        [MenuItem("AR ChemLab/Stage 6/Highlight Reaction Conditions")]
        public static void HighlightReactionConditions()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);

            var splitting = AssetDatabase.LoadAssetAtPath<ExperimentDefinition>(ChemistryFolder + "/Experiment 02.asset");
            splitting.condition = "Electricity";
            EditorUtility.SetDirty(splitting);
            var dynamicFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans Dynamic.asset");
            dynamicFont.TryAddCharacters("►—");
            EditorUtility.SetDirty(dynamicFont);

            var bench = UnityEngine.Object.FindFirstObjectByType<LabBench>(FindObjectsInactive.Include);
            var benchSettings = new SerializedObject(bench);
            benchSettings.FindProperty("metal").objectReferenceValue = Stage3Setup.Lit("BondStick", new Color(0.8f, 0.83f, 0.85f));
            benchSettings.ApplyModifiedPropertiesWithoutUndo();

            Stage2Setup.LoadStyle();
            var canvas = GameObject.Find("ChemLab UI") ?? throw new InvalidOperationException("Missing ChemLab UI.");
            var safe = canvas.transform.Find("Safe Area");
            var first = AssetDatabase.LoadAssetAtPath<ExperimentDefinition>(ChemistryFolder + "/Experiment 01.asset");

            // Header: the chosen experiment's equation.
            var header = Equation(safe.Find("Experiment brief/Equation"), first);
            var flow = new SerializedObject(canvas.GetComponent<ExperimentFlow>());
            flow.FindProperty("equationView").objectReferenceValue = header;
            flow.ApplyModifiedPropertiesWithoutUndo();

            // Chooser cards: each card shows its own experiment's condition.
            var chooser = safe.Find("Experiment chooser");
            for (int i = 1; i <= 4; i++)
            {
                var experiment = AssetDatabase.LoadAssetAtPath<ExperimentDefinition>($"{ChemistryFolder}/Experiment 0{i}.asset");
                Equation(chooser.Find($"Experiment 0{i}/Card fill/Equation"), experiment);
            }

            // Result card: equation with condition, plus a condition tag beside the caption.
            var result = safe.Find("Reaction result");
            var resultEquation = Equation(result.Find("Equation"), first);
            var caption = result.Find("Caption").GetComponent<TMP_Text>();
            caption.rectTransform.sizeDelta = new Vector2(640, caption.rectTransform.sizeDelta.y);
            var oldTag = result.Find("Condition tag");
            if (oldTag != null)
                UnityEngine.Object.DestroyImmediate(oldTag.gameObject);
            var tag = Stage2Setup.Box(result, "Condition tag", 702, 30, 290, 46, new Color(0.3f, 0.13f, 0.07f));
            var tagLabel = Stage2Setup.Label(tag.transform, "Label", "CONDITION:  IGNITE", 0, 0, 290, 46, 20,
                new Color(1f, 0.6f, 0.32f), FontStyles.Bold);
            tagLabel.alignment = TextAlignmentOptions.Center;
            var resultSettings = new SerializedObject(canvas.GetComponent<ReactionResultUI>());
            resultSettings.FindProperty("equationView").objectReferenceValue = resultEquation;
            resultSettings.FindProperty("conditionTag").objectReferenceValue = tagLabel;
            resultSettings.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Reaction conditions highlighted: equations, spark igniter, result tag.");
        }

        // Adds (or refreshes) an EquationView on an equation label, showing the experiment's equation.
        private static EquationView Equation(Transform label, ExperimentDefinition experiment)
        {
            if (label == null)
                throw new InvalidOperationException("Missing equation label.");
            foreach (Transform child in label)
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            var view = label.GetComponent<EquationView>() ?? label.gameObject.AddComponent<EquationView>();
            var parts = experiment.equation.Split('→');
            var settings = new SerializedObject(view);
            settings.FindProperty("left").stringValue = parts[0].Trim();
            settings.FindProperty("condition").stringValue = experiment.condition;
            settings.FindProperty("right").stringValue = parts.Length > 1 ? parts[1].Trim() : "";
            settings.ApplyModifiedPropertiesWithoutUndo();
            label.GetComponent<TMP_Text>().text = parts[0].Trim();
            return view;
        }
    }
}
