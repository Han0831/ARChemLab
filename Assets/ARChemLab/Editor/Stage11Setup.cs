using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 11: the step guide for every experiment - a step bar under the experiment brief, and an overlay
    // layer for the highlight ring, frame, arrow and demo fingertip.
    public static class Stage11Setup
    {
        [MenuItem("AR ChemLab/Stage 11/Add Step Guide")]
        public static void AddStepGuide()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            Stage2Setup.LoadStyle();
            var canvas = GameObject.Find("ChemLab UI") ?? throw new InvalidOperationException("Missing ChemLab UI.");
            var safe = canvas.transform.Find("Safe Area");
            foreach (var name in new[] { "Step bar", "Guide layer" })
            {
                var old = safe.Find(name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }

            // The step bar takes the row under the brief; the observations line moves below it.
            var bar = Stage2Setup.Box(safe, "Step bar", 28, 300, 1024, 78, new Color(0.04f, 0.15f, 0.14f, 0.94f));
            bar.transform.SetSiblingIndex(safe.Find("Observations").GetSiblingIndex());
            var step = Stage2Setup.Label(bar.transform, "Step", "STEP 1 / 9", 24, 0, 170, 78, 23, Stage2Setup.Mint, FontStyles.Bold);
            step.alignment = TextAlignmentOptions.MidlineLeft;
            var instruction = Stage2Setup.Label(bar.transform, "Instruction", "", 196, 0, 806, 78, 27, Color.white, FontStyles.Bold);
            instruction.alignment = TextAlignmentOptions.MidlineLeft;
            instruction.textWrappingMode = TextWrappingModes.Normal;
            ((RectTransform)safe.Find("Observations")).anchoredPosition = new Vector2(28, -390);

            // Full-screen layer for highlights, above the tray but below the result card and the chooser.
            var layer = new GameObject("Guide layer", typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(safe, false);
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            layer.SetSiblingIndex(safe.Find("Reaction result").GetSiblingIndex());

            var guide = canvas.GetComponent<StepGuide>() ?? canvas.AddComponent<StepGuide>();
            var settings = new SerializedObject(guide);
            settings.FindProperty("atoms").objectReferenceValue = UnityEngine.Object.FindFirstObjectByType<LabAtoms>(FindObjectsInactive.Include);
            settings.FindProperty("conditions").objectReferenceValue = UnityEngine.Object.FindFirstObjectByType<LabConditions>(FindObjectsInactive.Include);
            settings.FindProperty("tabs").objectReferenceValue = safe.Find("Element tray").GetComponent<TrayTabs>();
            settings.FindProperty("chemicals").objectReferenceValue = canvas.GetComponent<ElementSelectionUI>();
            settings.FindProperty("layer").objectReferenceValue = layer;
            settings.FindProperty("bar").objectReferenceValue = bar;
            settings.FindProperty("stepLabel").objectReferenceValue = step;
            settings.FindProperty("instruction").objectReferenceValue = instruction;
            settings.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            settings.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[AR ChemLab] Step guide added.");
        }
    }
}
