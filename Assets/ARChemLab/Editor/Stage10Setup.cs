using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 10: larger library cards. The condition cards keep their design size and are scaled up as a
    // whole, four per row, so nothing on them stretches. (The chemicals cards do the same at runtime.)
    public static class Stage10Setup
    {
        private const int PerRow = 4;
        private const float Gap = 16f, Left = 32f, Top = 12f, Width = 960f;

        [MenuItem("AR ChemLab/Stage 10/Enlarge Condition Cards")]
        public static void EnlargeConditionCards()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            var page = GameObject.Find("ChemLab UI").transform.Find("Safe Area/Element tray/Conditions page")
                ?? throw new InvalidOperationException("Missing Conditions page.");

            int index = 0;
            float bottom = Top;
            foreach (var card in page.GetComponentsInChildren<ConditionCard>(true))
            {
                var rect = (RectTransform)card.transform;
                var size = rect.sizeDelta; // design size, unchanged
                float scale = (Width - (PerRow - 1) * Gap) / PerRow / size.x;
                float x = Left + (index % PerRow) * (size.x * scale + Gap);
                float y = Top + (index / PerRow) * (size.y * scale + Gap);
                rect.anchoredPosition = new Vector2(x, -y);
                rect.localScale = Vector3.one * scale;
                bottom = Mathf.Max(bottom, y + size.y * scale);
                index++;
            }
            var hint = (RectTransform)page.Find("Hint");
            hint.anchoredPosition = new Vector2(Left, -(bottom + 24f));
            hint.sizeDelta = new Vector2(Width, 120f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[AR ChemLab] {index} condition cards enlarged, {PerRow} per row.");
        }
    }
}
