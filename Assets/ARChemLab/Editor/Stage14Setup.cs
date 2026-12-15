using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ARChemLab.Editor
{
    // Stage 14: a shared table. Re-run after anything that rebuilds the experiment list.
    public static class Stage14Setup
    {
        [MenuItem("AR ChemLab/Stage 14/Add Shared Table")]
        public static void AddSharedTable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            Stage2Setup.LoadStyle();
            var canvas = GameObject.Find("ChemLab UI");
            var safe = canvas.transform.Find("Safe Area");
            var chooser = safe.Find("Experiment chooser");
            var header = safe.Find("Header");
            foreach (var (parent, name) in new[] { (chooser, "Host"), (chooser, "Join"), (chooser, "Shared status"), (chooser, "Rooms"), (header, "Control") })
            {
                var old = parent.Find(name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            var slate = new Color(0.13f, 0.19f, 0.23f);
            var host = Button(chooser, "Host", 660, 108, 176, 84, Stage2Setup.Mint, Stage2Setup.Ink, 28, out var hostLabel);
            var join = Button(chooser, "Join", 852, 108, 176, 84, slate, Color.white, 28, out var joinLabel);
            var status = Stage2Setup.Label(chooser, "Shared status", "", 56, 256, 968, 30, 21, Stage2Setup.Mint, FontStyles.Bold);
            chooser.Find("Title").GetComponent<RectTransform>().sizeDelta = new Vector2(590, 70);
            chooser.Find("Title").GetComponent<TMP_Text>().fontSize = 50;

            var rooms = Stage2Setup.Box(chooser, "Rooms", 28, 290, 1024, 620, new Color(0.04f, 0.08f, 0.11f, 1f));
            rooms.raycastTarget = true;
            Stage2Setup.Label(rooms.transform, "Title", "Nearby tables", 40, 30, 900, 50, 38, Color.white, FontStyles.Bold);
            var buttons = new Button[4];
            var labels = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
                buttons[i] = Button(rooms.transform, "Room " + i, 40, 100 + i * 104, 944, 88, slate, Color.white, 30, out labels[i]);
            var note = Stage2Setup.Label(rooms.transform, "Note", "", 40, 526, 944, 80, 25, Stage2Setup.Muted);
            note.textWrappingMode = TextWrappingModes.Normal;

            var control = Button(header, "Control", 740, 62, 256, 62, Stage2Setup.Mint, Stage2Setup.Ink, 22, out var controlLabel);
            control.gameObject.SetActive(false);
            rooms.gameObject.SetActive(false);

            var atoms = UnityEngine.Object.FindFirstObjectByType<LabAtoms>(FindObjectsInactive.Include);
            var bench = UnityEngine.Object.FindFirstObjectByType<LabBench>(FindObjectsInactive.Include);
            var shared = canvas.GetComponent<SharedLab>();
            if (shared == null) shared = canvas.AddComponent<SharedLab>();
            var s = new SerializedObject(shared);
            void Set(string name, UnityEngine.Object value) => s.FindProperty(name).objectReferenceValue = value;
            void SetAll(string name, UnityEngine.Object[] values)
            {
                var list = s.FindProperty(name);
                list.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            Set("atoms", atoms); Set("bench", bench);
            Set("conditions", UnityEngine.Object.FindFirstObjectByType<LabConditions>(FindObjectsInactive.Include));
            Set("flow", canvas.GetComponent<ExperimentFlow>());
            Set("scanner", canvas.GetComponent<LabSurfaceScanner>());
            Set("library", AssetDatabase.LoadAssetAtPath<ChemicalLibrary>("Assets/ARChemLab/Chemistry/Chemical Library.asset"));
            SetAll("experiments", All<ExperimentDefinition>());
            SetAll("allConditions", All<ConditionDefinition>());
            Set("glow", new SerializedObject(bench).FindProperty("glow").objectReferenceValue);
            Set("font", hostLabel.font);
            Set("hostButton", host); Set("hostLabel", hostLabel); Set("joinButton", join); Set("joinLabel", joinLabel);
            Set("statusLabel", status); Set("roomsPanel", rooms.gameObject); Set("roomsNote", note);
            SetAll("roomButtons", buttons); SetAll("roomLabels", labels);
            Set("tagline", header.Find("Tagline").GetComponent<TMP_Text>());
            Set("badge", header.Find("Tracking badge").GetComponent<RectTransform>());
            Set("controlButton", control); Set("controlLabel", controlLabel);
            s.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[AR ChemLab] Shared table added.");
        }

        private static T[] All<T>() where T : UnityEngine.Object
            => AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/ARChemLab/Chemistry" })
                .Select(id => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id))).ToArray();

        private static Button Button(Transform parent, string name, float x, float y, float width, float height, Color fill, Color ink, float size, out TMP_Text label)
        {
            var box = Stage2Setup.Box(parent, name, x, y, width, height, fill);
            box.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box;
            label = Stage2Setup.Label(box.transform, "Label", name, 0, 0, width, height, size, ink, FontStyles.Bold);
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }
    }
}
