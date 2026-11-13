using System;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ARChemLab.Editor
{
    // Stage 5: the reaction. Ignite, watch the atoms rearrange into water, then count the atoms.
    public static class Stage5Setup
    {
        [MenuItem("AR ChemLab/Stage 5/Add Reaction And Result")]
        public static void AddReactionAndResult()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);

            var experiment = AssetDatabase.LoadAssetAtPath<ExperimentDefinition>("Assets/ARChemLab/Chemistry/Experiment 01.asset")
                ?? throw new InvalidOperationException("Run AR ChemLab > Stage 4 first.");
            experiment.observation = "The water forms as hot vapour: the jar fogs up, then the vapour condenses into droplets on the cooler glass.";
            experiment.condenses = true;
            EditorUtility.SetDirty(experiment);

            var droplet = Stage3Setup.Lit("WaterDroplet", new Color(0.74f, 0.88f, 0.98f));
            droplet.SetFloat("_Smoothness", 0.95f);
            EditorUtility.SetDirty(droplet);
            var bench = UnityEngine.Object.FindFirstObjectByType<LabBench>(FindObjectsInactive.Include);
            var benchSettings = new SerializedObject(bench);
            benchSettings.FindProperty("droplet").objectReferenceValue = droplet;
            benchSettings.ApplyModifiedPropertiesWithoutUndo();

            BuildResultPanel();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Reaction, condensation and result card added.");
        }

        // The result card sits exactly over the element tray.
        private static void BuildResultPanel()
        {
            Stage2Setup.LoadStyle();
            var canvas = GameObject.Find("ChemLab UI") ?? throw new InvalidOperationException("Missing ChemLab UI.");
            var safe = canvas.transform.Find("Safe Area");
            var old = safe.Find("Reaction result");
            if (old != null)
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            var tray = (RectTransform)safe.Find("Element tray");

            var mint = Stage2Setup.Mint;
            var muted = Stage2Setup.Muted;
            var panel = Stage2Setup.Box(safe, "Reaction result", 0, 0, 0, 0, Stage2Setup.Ink);
            var rect = panel.rectTransform;
            rect.anchorMin = tray.anchorMin; rect.anchorMax = tray.anchorMax; rect.pivot = tray.pivot;
            rect.anchoredPosition = tray.anchoredPosition; rect.sizeDelta = tray.sizeDelta;
            panel.color = new Color(Stage2Setup.Ink.r, Stage2Setup.Ink.g, Stage2Setup.Ink.b, 1f);
            panel.raycastTarget = true;
            var chooser = safe.Find("Experiment chooser");
            panel.transform.SetSiblingIndex(chooser != null ? chooser.GetSiblingIndex() : safe.childCount - 1);

            Stage2Setup.Box(panel.transform, "Handle", 460, 14, 104, 5, new Color(0.27f, 0.36f, 0.40f));
            var caption = Stage2Setup.Label(panel.transform, "Caption", "REACTION COMPLETE", 32, 40, 960, 28, 21, mint, FontStyles.Bold);
            var equation = Stage2Setup.Label(panel.transform, "Equation", "", 32, 78, 960, 64, 46, Color.white, FontStyles.Bold);
            Stage2Setup.Box(panel.transform, "Divider", 32, 160, 960, 1, new Color(0.18f, 0.26f, 0.30f), null, false);
            Stage2Setup.Label(panel.transform, "Count caption", "COUNT THE ATOMS", 32, 182, 960, 28, 21, mint, FontStyles.Bold);
            var table = Stage2Setup.Label(panel.transform, "Atom table", "", 32, 220, 960, 150, 31, Color.white);
            table.lineSpacing = 18;
            var conclusion = Stage2Setup.Label(panel.transform, "Conclusion", "", 32, 392, 960, 190, 26, new Color(0.80f, 0.85f, 0.86f));

            var result = canvas.GetComponent<ReactionResultUI>() ?? canvas.AddComponent<ReactionResultUI>();
            var again = Button(panel.transform, "Try again", 32, mint, Stage2Setup.Ink);
            var back = Button(panel.transform, "Experiments", 522, new Color(0.13f, 0.19f, 0.23f), Color.white);
            UnityEventTools.AddPersistentListener(again.onClick, result.TryAgain);
            UnityEventTools.AddPersistentListener(back.onClick, result.BackToExperiments);

            var settings = new SerializedObject(result);
            settings.FindProperty("panel").objectReferenceValue = panel.gameObject;
            settings.FindProperty("caption").objectReferenceValue = caption;
            settings.FindProperty("equation").objectReferenceValue = equation;
            settings.FindProperty("table").objectReferenceValue = table;
            settings.FindProperty("conclusion").objectReferenceValue = conclusion;
            settings.FindProperty("atoms").objectReferenceValue = UnityEngine.Object.FindFirstObjectByType<LabAtoms>(FindObjectsInactive.Include);
            settings.FindProperty("flow").objectReferenceValue = canvas.GetComponent<ExperimentFlow>();
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Button Button(Transform parent, string text, float x, Color fill, Color ink)
        {
            var box = Stage2Setup.Box(parent, text + " button", x, 612, 470, 92, fill);
            box.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box;
            var label = Stage2Setup.Label(box.transform, "Label", text, 0, 0, 470, 92, 30, ink, FontStyles.Bold);
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }
    }
}
