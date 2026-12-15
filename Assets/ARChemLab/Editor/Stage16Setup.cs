using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 16: experiment 05, elephant toothpaste. Hydrogen peroxide in a measuring cylinder, dish soap with a
    // little colouring, then the catalyst (potassium iodide solution) from the conditions library: oxygen forms
    // all at once and bursts out as a column of foam. A glowing splint relights in it.
    public static class Stage16Setup
    {
        private const string Root = "Assets/ARChemLab";
        private const string ChemistryFolder = Root + "/Chemistry";

        [MenuItem("AR ChemLab/Stage 16/Add Elephant Toothpaste")]
        public static void AddElephantToothpaste()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);

            var hydrogen = Stage12Setup.Load<ElementDefinition>(Root + "/Elements/Hydrogen.asset");
            var oxygen = Stage12Setup.Load<ElementDefinition>(Root + "/Elements/Oxygen.asset");
            var water = Stage12Setup.Load<MoleculeDefinition>(ChemistryFolder + "/H2O.asset");
            var oxygenGas = Stage12Setup.Load<MoleculeDefinition>(ChemistryFolder + "/O2.asset");

            var peroxide = Stage12Setup.Substance("H2O2", "H<sub>2</sub>O<sub>2</sub>", "Hydrogen peroxide", MatterState.Liquid, "34.01",
                new Color(0.55f, 0.82f, 0.9f),
                "Looks just like water, but each molecule has one extra O atom. It slowly breaks down into water and oxygen.",
                new[] { hydrogen, oxygen, oxygen, hydrogen });
            var soap = Stage12Setup.Substance("Dish soap", "Soap", "Dish soap", MatterState.Liquid, "",
                new Color(0.98f, 0.52f, 0.35f),
                "Washing-up liquid, with a little food colouring. It takes no part in the reaction, but it traps gas in bubbles.",
                Array.Empty<ElementDefinition>());

            var library = Stage12Setup.Load<ChemicalLibrary>(ChemistryFolder + "/Chemical Library.asset");
            library.substances = library.substances.Where(s => s != peroxide && s != soap).Append(peroxide).Append(soap).ToArray();
            EditorUtility.SetDirty(library);

            // The catalyst joins the conditions library: a beaker of potassium iodide solution.
            var catalyst = Stage12Setup.Load<ConditionDefinition>(ChemistryFolder + "/Conditions/Catalyst.asset");
            catalyst.displayName = "Catalyst";
            catalyst.arrowLabel = "catalyst";
            catalyst.toolName = "Catalyst beaker";
            catalyst.tool = ConditionTool.CatalystDropper;
            catalyst.note = "A catalyst speeds a reaction up and is not used up. Here: potassium iodide solution, KI.";
            catalyst.actionPrompt = "Pour in the catalyst";
            catalyst.toolHint = "Tap to pour";
            catalyst.available = true;
            EditorUtility.SetDirty(catalyst);
            var ignite = Stage12Setup.Load<ConditionDefinition>(ChemistryFolder + "/Conditions/Ignite.asset");
            var heat = Stage12Setup.Load<ConditionDefinition>(ChemistryFolder + "/Conditions/Heat.asset");
            var electricity = Stage12Setup.Load<ConditionDefinition>(ChemistryFolder + "/Conditions/Electricity.asset");

            const string path = ChemistryFolder + "/Experiment 05.asset";
            var experiment = AssetDatabase.LoadAssetAtPath<ExperimentDefinition>(path);
            if (experiment == null)
            {
                experiment = ScriptableObject.CreateInstance<ExperimentDefinition>();
                AssetDatabase.CreateAsset(experiment, path);
            }
            experiment.number = "05";
            experiment.title = "Elephant toothpaste";
            experiment.equation = "2H<sub>2</sub>O<sub>2</sub>  →  2H<sub>2</sub>O + O<sub>2</sub>";
            experiment.tags = "Decomposition  ·  Catalyst";
            experiment.condition = "Catalyst";
            experiment.playable = true;
            experiment.requiredCondition = catalyst;
            experiment.vessel = VesselKind.Cylinder;
            experiment.supply = ReactantSupply.PourLiquid;
            experiment.supplyName = "hydrogen peroxide";
            experiment.solidPiece = null;
            experiment.solidName = "";
            experiment.indicator = null;
            experiment.dropwise = null;
            experiment.additive = soap;
            experiment.observation = "";
            experiment.condenses = false;
            experiment.idleNote = "Only a few tiny bubbles: hydrogen peroxide does break down into water and oxygen by itself, " +
                "but so slowly it would take months. The reaction needs its condition: a catalyst.";
            experiment.readyNote = "Catalyst ready. Stand back: this one is fast.";
            experiment.takeaway = "A catalyst speeds a reaction up without being used up: KI makes H<sub>2</sub>O<sub>2</sub> " +
                "give off its oxygen in seconds.";
            experiment.blurb = "Pour a catalyst into hydrogen peroxide and soap, and a column of foam bursts out.";
            experiment.parSeconds = 150f;
            experiment.wrongConditions = new[]
            {
                new ConditionFeedback { condition = ignite, explanation = "A spark adds a burst of energy, but hydrogen peroxide is " +
                    "not a gas mixture that can be lit. What it needs is something to speed up its breakdown." },
                new ConditionFeedback { condition = heat, explanation = "Warming speeds it up a little, but far too little to see. " +
                    "It needs something that takes part and comes out unchanged." },
                new ConditionFeedback { condition = electricity, explanation = "An electric current splits water, but it does not " +
                    "make hydrogen peroxide break down any faster." },
            };
            experiment.observations = new[]
            {
                new Observation { text = "Foam bursts out", moment = ObservationMoment.Foam },
                new Observation { text = "Gets hot, steams", moment = ObservationMoment.Warm },
                new Observation { text = "Glowing splint relights", moment = ObservationMoment.Relights },
            };
            experiment.reactants = new[] { Stage12Setup.Amount(peroxide, 2) };
            experiment.products = new[] { Stage12Setup.Amount(water, 2), Stage12Setup.Amount(oxygenGas, 1) };
            EditorUtility.SetDirty(experiment);
            AssetDatabase.SaveAssets();

            // The fifth card in the reaction carousel.
            var screens = UnityEngine.Object.FindFirstObjectByType<AppScreens>(FindObjectsInactive.Include);
            if (screens != null)
            {
                var settings = new SerializedObject(screens);
                var list = settings.FindProperty("experiments");
                bool listed = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == experiment) listed = true;
                if (!listed)
                {
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = experiment;
                }
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            else
                Debug.LogWarning("[AR ChemLab] AppScreens not found: run Stage 15 first.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Experiment 05, elephant toothpaste, is ready.");
        }
    }
}
