using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ARChemLab.Editor
{
    // Stage 4: choose an experiment first, then build its reactants as ball-and-stick molecules.
    public static class Stage4Setup
    {
        private const string Root = "Assets/ARChemLab";
        private const string ChemistryFolder = Root + "/Chemistry";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        [MenuItem("AR ChemLab/Stage 4/Add Experiments And Molecules")]
        public static void AddExperimentsAndMolecules()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            Directory.CreateDirectory(ChemistryFolder);
            AddArrowFallback();

            var hydrogen = Load<ElementDefinition>(Root + "/Elements/Hydrogen.asset");
            var oxygen = Load<ElementDefinition>(Root + "/Elements/Oxygen.asset");
            var h2 = Molecule("H2", "H<sub>2</sub>", "Hydrogen gas", true,
                "Hydrogen gas is made of H<sub>2</sub> molecules: two H atoms joined by a bond.",
                new[] { hydrogen, hydrogen }, new[] { new Vector3(-0.018f, 0, 0), new Vector3(0.018f, 0, 0) },
                new[] { new Vector2Int(0, 1) });
            var o2 = Molecule("O2", "O<sub>2</sub>", "Oxygen gas", true,
                "Oxygen gas is made of O<sub>2</sub> molecules: two O atoms joined together.",
                new[] { oxygen, oxygen }, new[] { new Vector3(-0.023f, 0, 0), new Vector3(0.023f, 0, 0) },
                new[] { new Vector2Int(0, 1) });
            // Water is bent: the two O-H bonds open at about 104.5 degrees.
            float half = 104.5f * 0.5f * Mathf.Deg2Rad, bond = 0.036f;
            var water = Molecule("H2O", "H<sub>2</sub>O", "Water", false,
                "A water molecule: one O atom bonded to two H atoms, bent like a V.",
                new[] { oxygen, hydrogen, hydrogen },
                new[] { new Vector3(0, 0.006f, 0),
                    new Vector3(-bond * Mathf.Sin(half), 0.006f - bond * Mathf.Cos(half), 0),
                    new Vector3(bond * Mathf.Sin(half), 0.006f - bond * Mathf.Cos(half), 0) },
                new[] { new Vector2Int(0, 1), new Vector2Int(0, 2) });

            const string arrow = "  →  ";
            var experiments = new[]
            {
                Experiment("01", "Making water", "2H<sub>2</sub> + O<sub>2</sub>" + arrow + "2H<sub>2</sub>O",
                    "Combination  ·  Ignite", "Ignite", true,
                    new[] { Amount(h2, 2), Amount(o2, 1) }, new[] { Amount(water, 2) }),
                Experiment("02", "Splitting water", "2H<sub>2</sub>O" + arrow + "2H<sub>2</sub> + O<sub>2</sub>",
                    "Decomposition  ·  Electricity", "Electricity", true,
                    new[] { Amount(water, 2) }, new[] { Amount(h2, 2), Amount(o2, 1) }),
                // Stage 12 fills in its reactants, balance and observations.
                Experiment("03", "Iron and copper sulfate", "Fe + CuSO<sub>4</sub>" + arrow + "FeSO<sub>4</sub> + Cu",
                    "Displacement  ·  Mass conserved", "", true),
                // Stage 13 fills in its reactants, flask and observations.
                Experiment("04", "Neutralisation", "NaOH + HCl" + arrow + "NaCl + H<sub>2</sub>O",
                    "Acid + base  ·  Indicator", "", true),
            };

            var atoms = UnityEngine.Object.FindFirstObjectByType<LabAtoms>(FindObjectsInactive.Include)
                ?? throw new InvalidOperationException("Run AR ChemLab > Stage 3 > Add Atoms first.");
            var settings = new SerializedObject(atoms);
            settings.FindProperty("glowMaterial").objectReferenceValue =
                Stage3Setup.Unlit("MoleculeGlow", new Color(0.62f, 0.95f, 0.86f, 0.3f), true, 2980);
            settings.FindProperty("bondMaterial").objectReferenceValue =
                Stage3Setup.Lit("BondStick", new Color(0.8f, 0.83f, 0.85f));
            settings.ApplyModifiedPropertiesWithoutUndo();

            BuildChooser(experiments, atoms);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Experiments, molecules and the experiment chooser added.");
        }

        // Rebuilds the chooser cards from the experiment assets as they are now.
        public static void RebuildChooser()
        {
            var experiments = new ExperimentDefinition[4];
            for (int i = 0; i < experiments.Length; i++)
                experiments[i] = Load<ExperimentDefinition>($"{ChemistryFolder}/Experiment {i + 1:00}.asset");
            BuildChooser(experiments, UnityEngine.Object.FindFirstObjectByType<LabAtoms>(FindObjectsInactive.Include));
        }

        // Full-screen list shown before scanning. Playable experiments get a START button; the rest are previews.
        private static void BuildChooser(ExperimentDefinition[] experiments, LabAtoms atoms)
        {
            Stage2Setup.LoadStyle();
            var canvas = GameObject.Find("ChemLab UI") ?? throw new InvalidOperationException("Missing ChemLab UI.");
            var safe = canvas.transform.Find("Safe Area");
            var old = safe.Find("Experiment chooser");
            if (old != null)
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            var page = Stage2Setup.Box(safe, "Experiment chooser", 0, 0, 0, 0, new Color(0.025f, 0.05f, 0.075f, 1f), null, false);
            var pageRect = page.rectTransform;
            pageRect.anchorMin = Vector2.zero; pageRect.anchorMax = Vector2.one;
            pageRect.offsetMin = pageRect.offsetMax = Vector2.zero;
            page.raycastTarget = true; // block touches to the camera view behind it
            page.transform.SetAsLastSibling();

            var mint = Stage2Setup.Mint;
            var muted = Stage2Setup.Muted;
            Stage2Setup.Label(page.transform, "Caption", "AR CHEMLAB   /   JUNIOR CHEMISTRY", 56, 96, 900, 30, 22, mint, FontStyles.Bold);
            Stage2Setup.Label(page.transform, "Title", "Choose an experiment", 56, 136, 960, 70, 54, Color.white, FontStyles.Bold);
            Stage2Setup.Label(page.transform, "Subtitle", "Build the reactants atom by atom, then watch them react.", 56, 214, 960, 40, 27, muted);

            var flow = canvas.GetComponent<ExperimentFlow>() ?? canvas.AddComponent<ExperimentFlow>();
            float y = 290;
            foreach (var experiment in experiments)
            {
                var button = Card(page.transform, experiment, y);
                UnityEventTools.AddObjectPersistentListener<ExperimentDefinition>(button.onClick, flow.Choose, experiment);
                y += 250;
            }
            var note = Stage2Setup.Label(page.transform, "Note", "Pick an experiment to begin.", 56, y + 10, 968, 80, 25, muted);
            note.alignment = TextAlignmentOptions.Center;

            var brief = safe.Find("Experiment brief");
            var settings = new SerializedObject(flow);
            settings.FindProperty("chooser").objectReferenceValue = page.gameObject;
            settings.FindProperty("chooserNote").objectReferenceValue = note;
            settings.FindProperty("eyebrow").objectReferenceValue = brief.Find("Eyebrow").GetComponent<TMP_Text>();
            settings.FindProperty("scanner").objectReferenceValue = canvas.GetComponent<LabSurfaceScanner>();
            settings.FindProperty("atoms").objectReferenceValue = atoms;
            settings.ApplyModifiedPropertiesWithoutUndo();
            brief.Find("Equation").GetComponent<TMP_Text>().text = experiments[0].equation;
        }

        private static Button Card(Transform page, ExperimentDefinition experiment, float y)
        {
            var mint = Stage2Setup.Mint;
            var muted = Stage2Setup.Muted;
            bool open = experiment.playable;
            var outline = Stage2Setup.Box(page, "Experiment " + experiment.number, 28, y, 1024, 226,
                open ? mint : new Color(0.2f, 0.28f, 0.33f));
            var fill = Stage2Setup.Box(outline.transform, "Card fill", 3, 3, 1018, 220, new Color(0.065f, 0.11f, 0.14f));
            fill.raycastTarget = true;
            var button = outline.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            Stage2Setup.Label(fill.transform, "Number", experiment.number, 30, 26, 80, 44, 34, open ? mint : muted, FontStyles.Bold);
            Stage2Setup.Label(fill.transform, "Title", experiment.title, 118, 22, 620, 52, 40, open ? Color.white : new Color(0.8f, 0.85f, 0.87f), FontStyles.Bold);
            Stage2Setup.Label(fill.transform, "Equation", experiment.equation, 118, 84, 870, 52, 36, open ? Color.white : muted);
            Stage2Setup.Label(fill.transform, "Tags", experiment.tags.ToUpperInvariant(), 118, 152, 700, 34, 22, muted);
            var pill = Stage2Setup.Box(fill.transform, "Status", 774, 26, 220, 50, open ? mint : new Color(0.13f, 0.19f, 0.23f));
            var status = Stage2Setup.Label(pill.transform, "Status label", open ? "START" : "COMING SOON", 0, 0, 220, 50, 21,
                open ? Stage2Setup.Ink : muted, FontStyles.Bold);
            status.alignment = TextAlignmentOptions.Center;
            return button;
        }

        // LiberationSans SDF ships a static atlas without the reaction arrow; a dynamic fallback built
        // from the same font file supplies it (and any other missing glyph) at runtime.
        private static void AddArrowFallback()
        {
            var main = Load<TMP_FontAsset>(FontPath);
            const string path = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans Dynamic.asset";
            var dynamic = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (dynamic == null)
            {
                var source = Load<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
                dynamic = TMP_FontAsset.CreateFontAsset(source, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 512, 512);
                dynamic.name = "LiberationSans Dynamic";
                AssetDatabase.CreateAsset(dynamic, path);
                dynamic.atlasTextures[0].name = "LiberationSans Dynamic Atlas";
                AssetDatabase.AddObjectToAsset(dynamic.atlasTextures[0], dynamic);
                dynamic.material.name = "LiberationSans Dynamic Material";
                AssetDatabase.AddObjectToAsset(dynamic.material, dynamic);
            }
            dynamic.TryAddCharacters("→←×·");
            EditorUtility.SetDirty(dynamic);
            if (main.fallbackFontAssetTable == null)
                main.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
            if (!main.fallbackFontAssetTable.Contains(dynamic))
                main.fallbackFontAssetTable.Add(dynamic);
            EditorUtility.SetDirty(main);
        }

        private static MoleculeDefinition Molecule(string file, string formula, string name, bool gas, string fact,
            ElementDefinition[] atoms, Vector3[] positions, Vector2Int[] bonds)
        {
            var molecule = LoadOrCreate<MoleculeDefinition>(ChemistryFolder + "/" + file + ".asset");
            molecule.formula = formula; molecule.moleculeName = name; molecule.isGas = gas; molecule.fact = fact;
            molecule.atoms = atoms; molecule.positions = positions; molecule.bonds = bonds;
            EditorUtility.SetDirty(molecule);
            return molecule;
        }

        private static ExperimentDefinition Experiment(string number, string title, string equation, string tags,
            string condition, bool playable, MoleculeAmount[] reactants = null, MoleculeAmount[] products = null)
        {
            var experiment = LoadOrCreate<ExperimentDefinition>(ChemistryFolder + "/Experiment " + number + ".asset");
            experiment.number = number; experiment.title = title; experiment.equation = equation;
            experiment.tags = tags; experiment.condition = condition; experiment.playable = playable;
            // Experiments set up by a later stage keep the reactants that stage gave them.
            if (reactants != null || experiment.reactants == null) experiment.reactants = reactants ?? Array.Empty<MoleculeAmount>();
            if (products != null || experiment.products == null) experiment.products = products ?? Array.Empty<MoleculeAmount>();
            EditorUtility.SetDirty(experiment);
            return experiment;
        }

        private static MoleculeAmount Amount(MoleculeDefinition molecule, int count)
            => new MoleculeAmount { molecule = molecule, count = count };

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
            => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);
    }
}
