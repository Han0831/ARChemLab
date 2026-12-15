using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 12: experiment 03, an iron nail in copper sulfate solution on a balance. No condition is needed;
    // copper coats the nail, the blue fades to pale green, and the mass stays the same (mass conservation).
    public static class Stage12Setup
    {
        private const string Root = "Assets/ARChemLab";
        private const string ChemistryFolder = Root + "/Chemistry";

        [MenuItem("AR ChemLab/Stage 12/Add Iron And Copper Sulfate")]
        public static void AddIronAndCopperSulfate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);

            var hydrogen = Load<ElementDefinition>(Root + "/Elements/Hydrogen.asset");
            var carbon = Load<ElementDefinition>(Root + "/Elements/Carbon.asset");
            var oxygen = Load<ElementDefinition>(Root + "/Elements/Oxygen.asset");
            var sulfur = Element("Sulfur", "S", 16, "32.06",
                "A yellow non-metal. In copper sulfate and iron sulfate it sits in the sulfate ion, SO<sub>4</sub><sup>2−</sup>.",
                new Color(0.95f, 0.85f, 0.32f), new Color(0.9f, 0.78f, 0.2f), 0.0165f);
            var iron = Element("Iron", "Fe", 26, "55.845",
                "Nails, steel and many tools are mostly iron. Iron is more reactive than copper.",
                new Color(0.86f, 0.62f, 0.5f), new Color(0.55f, 0.57f, 0.6f), 0.016f);
            var copper = Element("Copper", "Cu", 29, "63.546",
                "A red-brown metal that carries electricity well, so it is used in wires.",
                new Color(0.95f, 0.56f, 0.36f), new Color(0.72f, 0.38f, 0.2f), 0.016f);

            var fe = Substance("Fe", "Fe", "Iron", MatterState.Solid, "55.85", iron.accent,
                "Solid iron: a metal made of iron atoms packed together.", new[] { iron });
            var cu = Substance("Cu", "Cu", "Copper", MatterState.Solid, "63.55", copper.accent,
                "Solid copper: a red-brown metal made of copper atoms.", new[] { copper });
            var copperSulfate = Substance("CuSO4", "CuSO<sub>4</sub>", "Copper sulfate solution", MatterState.Liquid, "159.6",
                new Color(0.38f, 0.62f, 1f),
                "Copper sulfate dissolved in water: a clear blue solution. The blue comes from copper ions, Cu<sup>2+</sup>.",
                new[] { copper, sulfur, oxygen, oxygen, oxygen, oxygen });
            var ironSulfate = Substance("FeSO4", "FeSO<sub>4</sub>", "Iron(II) sulfate solution", MatterState.Liquid, "151.9",
                new Color(0.6f, 0.88f, 0.66f),
                "Iron(II) sulfate dissolved in water: a pale green solution of Fe<sup>2+</sup> ions.",
                new[] { iron, sulfur, oxygen, oxygen, oxygen, oxygen });

            var library = Load<ChemicalLibrary>(ChemistryFolder + "/Chemical Library.asset");
            var water = Load<MoleculeDefinition>(ChemistryFolder + "/H2O.asset");
            // The shelf stays in a fixed order: elements by atomic number, then substances.
            library.elements = new[] { hydrogen, carbon, oxygen, iron };
            library.substances = new[] { water, copperSulfate };
            EditorUtility.SetDirty(library);

            var experiment = Load<ExperimentDefinition>(ChemistryFolder + "/Experiment 03.asset");
            experiment.number = "03";
            experiment.title = "Iron and copper sulfate";
            experiment.equation = "Fe + CuSO<sub>4</sub>  →  FeSO<sub>4</sub> + Cu";
            experiment.tags = "Displacement  ·  Mass conserved";
            experiment.condition = "";
            experiment.playable = true;
            experiment.requiredCondition = null;
            experiment.vessel = VesselKind.Balance;
            experiment.supply = ReactantSupply.PourLiquid;
            experiment.supplyName = "copper sulfate solution";
            experiment.solidPiece = iron;
            experiment.solidName = "iron nail";
            experiment.observation = "";
            experiment.condenses = false;
            experiment.idleNote = "";
            experiment.readyNote = "";
            experiment.takeaway = "Iron is more reactive than copper, so it takes copper's place in the solution.";
            experiment.wrongConditions = Array.Empty<ConditionFeedback>();
            experiment.observations = new[]
            {
                new Observation { text = "Copper on the nail", moment = ObservationMoment.ProductsForm },
                new Observation { text = "Blue → pale green", moment = ObservationMoment.ColourChange },
                new Observation { text = "Mass unchanged", moment = ObservationMoment.MassChecked },
            };
            experiment.reactants = new[] { Amount(fe, 1), Amount(copperSulfate, 1) };
            experiment.products = new[] { Amount(ironSulfate, 1), Amount(cu, 1) };
            EditorUtility.SetDirty(experiment);
            AssetDatabase.SaveAssets();

            Stage4Setup.RebuildChooser();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Experiment 03, iron and copper sulfate, is ready.");
        }

        internal static ElementDefinition Element(string name, string symbol, int number, string mass, string description,
            Color accent, Color atomColour, float radius)
        {
            string path = $"{Root}/Elements/{name}.asset";
            var element = AssetDatabase.LoadAssetAtPath<ElementDefinition>(path);
            if (element == null)
            {
                element = ScriptableObject.CreateInstance<ElementDefinition>();
                AssetDatabase.CreateAsset(element, path);
            }
            element.symbol = symbol;
            element.elementName = name;
            element.atomicNumber = number;
            element.atomicMass = mass;
            element.description = description;
            element.accent = accent;
            element.atomMaterial = Stage3Setup.Lit("Atom" + name, atomColour);
            element.atomRadius = radius;
            EditorUtility.SetDirty(element);
            return element;
        }

        // A substance on the shelf. Its atoms only matter for counting (the result card's atom table).
        internal static MoleculeDefinition Substance(string file, string formula, string name, MatterState state, string molarMass,
            Color accent, string fact, ElementDefinition[] atoms)
        {
            string path = $"{ChemistryFolder}/{file}.asset";
            var substance = AssetDatabase.LoadAssetAtPath<MoleculeDefinition>(path);
            if (substance == null)
            {
                substance = ScriptableObject.CreateInstance<MoleculeDefinition>();
                AssetDatabase.CreateAsset(substance, path);
            }
            substance.formula = formula;
            substance.moleculeName = name;
            substance.state = state;
            substance.isGas = false;
            substance.molarMass = molarMass;
            substance.accent = accent;
            substance.fact = fact;
            substance.atoms = atoms;
            substance.positions = new Vector3[atoms.Length];
            for (int i = 0; i < atoms.Length; i++)
                substance.positions[i] = new Vector3(0.02f * i, 0f, 0f);
            substance.bonds = Array.Empty<Vector2Int>();
            EditorUtility.SetDirty(substance);
            return substance;
        }

        internal static MoleculeAmount Amount(MoleculeDefinition molecule, int count)
            => new MoleculeAmount { molecule = molecule, count = count };

        internal static T Load<T>(string path) where T : UnityEngine.Object
            => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);
    }
}
