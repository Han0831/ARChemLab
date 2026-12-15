using System;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine.UI;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 9: independent, fixed-order Elements and Substances libraries share a details panel.
    public static class Stage9Setup
    {
        private const string Root = "Assets/ARChemLab";

        [MenuItem("AR ChemLab/Stage 9/Add Chemicals Library")]
        public static void AddChemicalsLibrary()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);

            var hydrogen = Load<ElementDefinition>(Root + "/Elements/Hydrogen.asset");
            var oxygen = Load<ElementDefinition>(Root + "/Elements/Oxygen.asset");
            var carbon = AssetDatabase.LoadAssetAtPath<ElementDefinition>(Root + "/Elements/Carbon.asset");
            if (carbon == null)
            {
                carbon = ScriptableObject.CreateInstance<ElementDefinition>();
                AssetDatabase.CreateAsset(carbon, Root + "/Elements/Carbon.asset");
            }
            carbon.symbol = "C"; carbon.elementName = "Carbon"; carbon.atomicNumber = 6; carbon.atomicMass = "12.011";
            carbon.description = "Charcoal, graphite and diamond are all carbon. Burning carbon in oxygen gives carbon dioxide, CO<sub>2</sub>.";
            carbon.accent = new Color(0.74f, 0.78f, 0.82f);
            carbon.atomMaterial = Stage3Setup.Lit("AtomCarbon", new Color(0.16f, 0.17f, 0.18f));
            carbon.atomRadius = 0.0155f;
            EditorUtility.SetDirty(carbon);

            Substance("H2", MatterState.Gas, "2.016", new Color(0.51f, 0.92f, 0.77f));
            Substance("O2", MatterState.Gas, "32.00", new Color(1f, 0.6f, 0.48f));
            var water = Substance("H2O", MatterState.Liquid, "18.02", new Color(0.45f, 0.72f, 1f));

            string libraryPath = Root + "/Chemistry/Chemical Library.asset";
            var library = AssetDatabase.LoadAssetAtPath<ChemicalLibrary>(libraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<ChemicalLibrary>();
                AssetDatabase.CreateAsset(library, libraryPath);
            }
            // A fixed shelf: elements in atomic-number order, then substances.
            library.elements = new[] { hydrogen, carbon, oxygen };
            library.substances = new[] { water };
            EditorUtility.SetDirty(library);

            Stage2Setup.LoadStyle();
            var canvas = GameObject.Find("ChemLab UI") ?? throw new InvalidOperationException("Missing ChemLab UI.");
            var tray = canvas.transform.Find("Safe Area/Element tray");
            foreach (var name in new[] { "Hydrogen card", "Oxygen card", "Library" })
            {
                var old = tray.Find(name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            tray.Find("Section title").GetComponent<TMP_Text>().text = "Chemicals";

            var area = Stage2Setup.Box(tray, "Library", 32, 146, 960, 186, Color.clear, null, false);
            area.raycastTarget = false;
            area.transform.SetSiblingIndex(tray.Find("Conditions page").GetSiblingIndex());
            Stage2Setup.Label(area.transform, "Elements caption", "ELEMENTS", 0, 0, 300, 24, 17, Stage2Setup.Mint, FontStyles.Bold);
            Stage2Setup.Label(area.transform, "Substances caption", "SUBSTANCES", 500, 0, 300, 24, 17, Stage2Setup.Mint, FontStyles.Bold);
            var elementsGrid = Stage2Setup.Box(area.transform, "Elements grid", 0, 28, 470, 156, Color.clear, null, false);
            var substancesGrid = Stage2Setup.Box(area.transform, "Substances grid", 500, 28, 460, 156, Color.clear, null, false);
            elementsGrid.raycastTarget = substancesGrid.raycastTarget = false;

            var panel = new SerializedObject(canvas.GetComponent<ElementSelectionUI>());
            panel.FindProperty("library").objectReferenceValue = library;
            panel.FindProperty("elementsGrid").objectReferenceValue = elementsGrid.rectTransform;
            panel.FindProperty("substancesGrid").objectReferenceValue = substancesGrid.rectTransform;
            panel.FindProperty("rounded").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/UI/RoundedPanel.png");
            panel.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            panel.ApplyModifiedPropertiesWithoutUndo();
            ConfigureLibraryTabs(tray, canvas);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Chemicals library added.");
        }

        [MenuItem("AR ChemLab/Stage 9/Apply Separate Library Tabs")]
        public static void ApplySeparateLibraryTabs()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            }
            Stage2Setup.LoadStyle();
            var canvas = GameObject.Find("ChemLab UI");
            ConfigureLibraryTabs(canvas.transform.Find("Safe Area/Element tray"), canvas);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[AR ChemLab] Three separate six-column library tabs configured.");
        }

        private static void ConfigureLibraryTabs(Transform tray, GameObject canvas)
        {
            var panel = new SerializedObject(canvas.GetComponent<ElementSelectionUI>());
            var elements = (RectTransform)panel.FindProperty("elementsGrid").objectReferenceValue;
            var substances = (RectTransform)panel.FindProperty("substancesGrid").objectReferenceValue;
            var area = (RectTransform)elements.parent;
            foreach (var name in new[] { "Elements caption", "Substances caption" })
            {
                var caption = area.Find(name);
                if (caption != null) UnityEngine.Object.DestroyImmediate(caption.gameObject);
            }
            Place(area, 32, 146, 960, 186);
            Place(elements, 0, 0, 960, 186);
            Place(substances, 0, 0, 960, 186);

            var details = tray.Find("Shared details") as RectTransform;
            if (details == null)
            {
                details = new GameObject("Shared details", typeof(RectTransform)).GetComponent<RectTransform>();
                details.SetParent(tray, false);
            }
            Place(details, 0, 0, 1024, 780);
            foreach (var name in new[] { "Divider", "Selected element disc", "Element name", "Element facts", "Element description", "Add atom", "Feedback" })
            {
                var child = tray.Find(name) as RectTransform;
                if (child == null) continue;
                var position = child.anchoredPosition;
                child.SetParent(details, false);
                child.anchoredPosition = position;
            }

            var elementsTab = tray.Find("Section title").GetComponent<TMP_Text>();
            var substancesTab = tray.Find("Substances tab")?.GetComponent<TMP_Text>()
                ?? Stage2Setup.Label(tray, "Substances tab", "Substances", 292, 74, 280, 58, 36, Stage2Setup.Muted, FontStyles.Bold);
            var conditionsTab = tray.Find("Conditions tab").GetComponent<TMP_Text>();
            Place(elementsTab.rectTransform, 32, 74, 240, 58);
            Place(substancesTab.rectTransform, 292, 74, 280, 58);
            Place(conditionsTab.rectTransform, 592, 74, 250, 58);
            elementsTab.text = "Elements";
            elementsTab.fontSize = substancesTab.fontSize = conditionsTab.fontSize = 36;
            var count = tray.Find("Element count").GetComponent<TMP_Text>();
            Place(count.rectTransform, 852, 92, 140, 30);
            count.fontSize = 19;
            var dotSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/UI/Disc.png");
            GameObject Dot(TMP_Text label, string text)
            {
                var old = label.transform.Find("Needed dot");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                float x = label.GetPreferredValues(text).x + 12;
                var dot = Stage2Setup.Box(label.transform, "Needed dot", x, 23, 12, 12, Stage2Setup.Mint, dotSprite);
                dot.raycastTarget = false;
                dot.gameObject.SetActive(false);
                return dot.gameObject;
            }
            var elementsDot = Dot(elementsTab, "Elements");
            var substancesDot = Dot(substancesTab, "Substances");

            var page = tray.Find("Conditions page");
            var hint = page.Find("Hint").GetComponent<TMP_Text>();
            Place(hint.rectTransform, 32, 220, 960, 170);
            hint.fontSize = 30;
            var cards = page.GetComponentsInChildren<ConditionCard>(true);
            float width = (960f - 5 * 10f) / 6;
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                Place((RectTransform)card.transform, 32 + (i % 6) * (width + 10), 12 + (i / 6) * 168, width, 150);
                var fill = card.transform.Find("Card fill");
                Place((RectTransform)fill, 3, 3, width - 6, 144);
                var name = fill.Find("Name").GetComponent<TMP_Text>();
                Place(name.rectTransform, 10, 12, width - 26, 40);
                name.fontSize = 21; name.textWrappingMode = TextWrappingModes.Normal;
                var tool = fill.Find("Tool").GetComponent<TMP_Text>();
                Place(tool.rectTransform, 10, 54, width - 26, 48);
                tool.fontSize = 17; tool.textWrappingMode = TextWrappingModes.Normal;
                var pill = fill.Find("Status");
                Place((RectTransform)pill, 10, 112, width - 26, 26);
                var status = pill.Find("Label").GetComponent<TMP_Text>();
                Place(status.rectTransform, 0, 0, width - 26, 26);
                status.text = status.text.Contains("COMING") || status.text == "SOON" ? "SOON" : "DRAG";
                status.fontSize = 18;
                var data = new SerializedObject(card);
                data.FindProperty("feedback").objectReferenceValue = hint;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            var tabs = tray.GetComponent<TrayTabs>();
            var refs = new SerializedObject(tabs);
            void Ref(string name, UnityEngine.Object value) => refs.FindProperty(name).objectReferenceValue = value;
            Ref("elementsTab", elementsTab); Ref("substancesTab", substancesTab);
            Ref("conditionsTab", conditionsTab); Ref("elementsGrid", elements.gameObject);
            Ref("substancesGrid", substances.gameObject); Ref("conditionsPage", page.gameObject);
            Ref("sharedDetails", details.gameObject); Ref("elementsNeededDot", elementsDot); Ref("substancesNeededDot", substancesDot);
            refs.ApplyModifiedPropertiesWithoutUndo();
            TabButton(elementsTab, tabs.ShowElements);
            TabButton(substancesTab, tabs.ShowSubstances);
            TabButton(conditionsTab, tabs.ShowConditions);
            tabs.ShowElements();
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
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

        private static MoleculeDefinition Substance(string file, MatterState state, string mass, Color accent)
        {
            var molecule = Load<MoleculeDefinition>(Root + "/Chemistry/" + file + ".asset");
            molecule.state = state;
            molecule.molarMass = mass;
            molecule.accent = accent;
            EditorUtility.SetDirty(molecule);
            return molecule;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
            => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);
    }
}
