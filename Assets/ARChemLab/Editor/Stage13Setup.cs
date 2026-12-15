using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 13: experiment 04, neutralisation. Sodium hydroxide solution in a conical flask, two drops of
    // phenolphthalein turn it pink, and hydrochloric acid goes in drop by drop until the pink is gone (pH 7).
    public static class Stage13Setup
    {
        private const string Root = "Assets/ARChemLab";
        private const string ChemistryFolder = Root + "/Chemistry";

        [MenuItem("AR ChemLab/Stage 13/Add Neutralisation")]
        public static void AddNeutralisation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);

            var hydrogen = Stage12Setup.Load<ElementDefinition>(Root + "/Elements/Hydrogen.asset");
            var carbon = Stage12Setup.Load<ElementDefinition>(Root + "/Elements/Carbon.asset");
            var oxygen = Stage12Setup.Load<ElementDefinition>(Root + "/Elements/Oxygen.asset");
            var sodium = Stage12Setup.Element("Sodium", "Na", 11, "22.990",
                "A soft, very reactive metal. In salt and in sodium hydroxide it is the ion Na<sup>+</sup>.",
                new Color(0.72f, 0.58f, 1f), new Color(0.65f, 0.45f, 0.95f), 0.017f);
            var chlorine = Stage12Setup.Element("Chlorine", "Cl", 17, "35.45",
                "A pale green, poisonous gas. In salt and in hydrochloric acid it is the ion Cl<sup>−</sup>.",
                new Color(0.55f, 0.88f, 0.42f), new Color(0.45f, 0.85f, 0.35f), 0.0165f);

            var sodiumHydroxide = Stage12Setup.Substance("NaOH", "NaOH", "Sodium hydroxide solution", MatterState.Liquid, "40.00",
                new Color(0.72f, 0.6f, 1f),
                "A strong base, dissolved in water as Na<sup>+</sup> and OH<sup>−</sup> ions. It looks just like water.",
                new[] { sodium, oxygen, hydrogen });
            var hydrochloricAcid = Stage12Setup.Substance("HCl", "HCl", "Hydrochloric acid", MatterState.Liquid, "36.46",
                new Color(1f, 0.72f, 0.4f),
                "A strong acid, dissolved in water as H<sup>+</sup> and Cl<sup>−</sup> ions. Colourless, and corrosive.",
                new[] { hydrogen, chlorine });
            var phenolphthalein = Stage12Setup.Substance("Phenolphthalein", "C<sub>20</sub>H<sub>14</sub>O<sub>4</sub>", "Phenolphthalein",
                MatterState.Liquid, "318.3", new Color(1f, 0.45f, 0.75f),
                "An indicator: colourless in acids and neutral solutions, pink in bases. A few drops are enough.",
                Array.Empty<ElementDefinition>());
            var salt = Stage12Setup.Substance("NaCl", "NaCl", "Sodium chloride solution", MatterState.Liquid, "58.44",
                new Color(0.88f, 0.92f, 0.95f), "Salt water: Na<sup>+</sup> and Cl<sup>−</sup> ions dissolved in water.",
                new[] { sodium, chlorine });
            var water = Stage12Setup.Load<MoleculeDefinition>(ChemistryFolder + "/H2O.asset");
            var copperSulfate = Stage12Setup.Load<MoleculeDefinition>(ChemistryFolder + "/CuSO4.asset");
            var iron = Stage12Setup.Load<ElementDefinition>(Root + "/Elements/Iron.asset");

            var library = Stage12Setup.Load<ChemicalLibrary>(ChemistryFolder + "/Chemical Library.asset");
            library.elements = new[] { hydrogen, carbon, oxygen, iron };
            library.substances = new[] { water, copperSulfate, sodiumHydroxide, hydrochloricAcid, phenolphthalein };
            EditorUtility.SetDirty(library);

            var experiment = Stage12Setup.Load<ExperimentDefinition>(ChemistryFolder + "/Experiment 04.asset");
            experiment.number = "04";
            experiment.title = "Neutralisation";
            experiment.equation = "NaOH + HCl  →  NaCl + H<sub>2</sub>O";
            experiment.tags = "Acid + base  ·  Indicator";
            experiment.condition = "";
            experiment.playable = true;
            experiment.requiredCondition = null;
            experiment.vessel = VesselKind.Flask;
            experiment.supply = ReactantSupply.PourLiquid;
            experiment.supplyName = "sodium hydroxide solution";
            experiment.solidPiece = null;
            experiment.solidName = "";
            experiment.indicator = phenolphthalein;
            experiment.dropwise = hydrochloricAcid;
            experiment.observation = "";
            experiment.condenses = false;
            experiment.idleNote = "";
            experiment.readyNote = "";
            experiment.takeaway = "Acid + base → salt + water: H<sup>+</sup> and OH<sup>−</sup> join to make water.";
            experiment.wrongConditions = Array.Empty<ConditionFeedback>();
            experiment.observations = new[]
            {
                new Observation { text = "Pink with indicator", moment = ObservationMoment.Indicator },
                new Observation { text = "Pink fades", moment = ObservationMoment.ColourChange },
                new Observation { text = "Colourless at pH 7", moment = ObservationMoment.Endpoint },
            };
            experiment.reactants = new[] { Stage12Setup.Amount(sodiumHydroxide, 1), Stage12Setup.Amount(hydrochloricAcid, 1) };
            experiment.products = new[] { Stage12Setup.Amount(salt, 1), Stage12Setup.Amount(water, 1) };
            EditorUtility.SetDirty(experiment);
            AssetDatabase.SaveAssets();

            Stage4Setup.RebuildChooser();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Experiment 04, neutralisation, is ready.");
        }
    }
}
