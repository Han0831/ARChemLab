using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 8: a second demo experiment, splitting water. Water is poured into an electrolysis cell, the
    // power supply comes from the conditions library, and gas collects at the electrodes in a 2 : 1 ratio.
    public static class Stage8Setup
    {
        private const string ChemistryFolder = "Assets/ARChemLab/Chemistry";

        // Rebuilds the scene from Stage 4 onward so every page (chooser, result card, tray) reflects the data.
        [MenuItem("AR ChemLab/Stage 8/Add Splitting Water")]
        public static void AddSplittingWater()
        {
            Stage4Setup.AddExperimentsAndMolecules();
            Stage5Setup.AddReactionAndResult();
            Stage6Setup.HighlightReactionConditions();
            Stage7Setup.AddConditionsLibrary();
            ConfigureExperiments();
        }

        public static void ConfigureExperiments()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);

            var making = Load("01");
            making.vessel = VesselKind.BellJar;
            making.supply = ReactantSupply.BuildFromAtoms;
            making.supplyName = "";
            making.idleNote = "";
            making.readyNote = "Safety: hydrogen mixed with oxygen explodes when lit, so in a real lab always test " +
                "hydrogen's purity first. Now press the button on the spark generator.";
            making.takeaway = "";
            making.wrongConditions = new[]
            {
                new ConditionFeedback { condition = Condition("Electricity"), explanation =
                    "The low-voltage supply makes no spark across the gas, so nothing starts the reaction: " +
                    "H<sub>2</sub> and O<sub>2</sub> stay unreacted." },
            };
            EditorUtility.SetDirty(making);

            var splitting = Load("02");
            splitting.vessel = VesselKind.ElectrolysisCell;
            splitting.supply = ReactantSupply.PourLiquid;
            splitting.supplyName = "water";
            splitting.idleNote = "Water fills the cell, yet nothing happens: water does not split apart by itself. " +
                "A reaction needs its condition. Here: electricity.";
            splitting.readyNote = "Pure water barely conducts, so a little sodium sulfate is dissolved in it to carry " +
                "the current, from a safe low-voltage DC supply. Now switch on the power supply.";
            splitting.observation = "Hydrogen gathers at the negative electrode and oxygen at the positive: " +
                "twice the volume of hydrogen.";
            splitting.condenses = false;
            splitting.takeaway = "Hydrogen at the negative electrode, oxygen at the positive, and twice as much " +
                "hydrogen: 2H<sub>2</sub> for every O<sub>2</sub>.";
            splitting.observations = new[]
            {
                new Observation { text = "Bubbles at both electrodes", moment = ObservationMoment.Ignition },
                new Observation { text = "Gas at − is twice the gas at +", moment = ObservationMoment.GasCollected },
            };
            splitting.wrongConditions = new[]
            {
                new ConditionFeedback { condition = Condition("Ignite"), explanation =
                    "A brief spark cannot split water: electrolysis needs a steady direct current flowing through the water." },
            };
            EditorUtility.SetDirty(splitting);

            var water = Stage3Setup.Unlit("WaterFill", new Color(0.36f, 0.64f, 0.95f, 0.3f), true, 3010);
            var bench = UnityEngine.Object.FindFirstObjectByType<LabBench>(FindObjectsInactive.Include);
            var benchSettings = new SerializedObject(bench);
            benchSettings.FindProperty("water").objectReferenceValue = water;
            benchSettings.ApplyModifiedPropertiesWithoutUndo();

            var tray = GameObject.Find("ChemLab UI").transform.Find("Safe Area/Element tray");
            var tabs = new SerializedObject(tray.GetComponent<TrayTabs>());
            tabs.FindProperty("availableConditions").intValue = 2;
            tabs.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Experiment 02, splitting water, is ready.");
        }

        private static ConditionDefinition Condition(string name)
            => AssetDatabase.LoadAssetAtPath<ConditionDefinition>($"{ChemistryFolder}/Conditions/{name}.asset")
               ?? throw new InvalidOperationException("Missing condition " + name);

        private static ExperimentDefinition Load(string number)
            => AssetDatabase.LoadAssetAtPath<ExperimentDefinition>($"{ChemistryFolder}/Experiment {number}.asset")
               ?? throw new InvalidOperationException("Missing experiment " + number);
    }
}
