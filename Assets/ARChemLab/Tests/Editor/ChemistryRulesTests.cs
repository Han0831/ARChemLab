using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ARChemLab.Tests
{
    public sealed class ChemistryRulesTests
    {
        private ElementDefinition hydrogen, oxygen;
        private MoleculeDefinition h2, o2, water;
        private ExperimentDefinition makingWater;

        [SetUp]
        public void CreateMakingWater()
        {
            hydrogen = Element("H");
            oxygen = Element("O");
            h2 = Molecule("H<sub>2</sub>", hydrogen, hydrogen);
            o2 = Molecule("O<sub>2</sub>", oxygen, oxygen);
            water = Molecule("H<sub>2</sub>O", oxygen, hydrogen, hydrogen);
            makingWater = ScriptableObject.CreateInstance<ExperimentDefinition>();
            makingWater.reactants = new[] { Amount(h2, 2), Amount(o2, 1) };
            makingWater.products = new[] { Amount(water, 2) };
        }

        [Test]
        public void AtomsNeededComeFromTheBalancedEquation()
        {
            Assert.That(ChemistryRules.RequiredAtoms(makingWater, hydrogen), Is.EqualTo(4));
            Assert.That(ChemistryRules.RequiredAtoms(makingWater, oxygen), Is.EqualTo(2));
            Assert.That(ChemistryRules.Elements(makingWater), Is.EqualTo(new[] { hydrogen, oxygen }));
        }

        [Test]
        public void OnlyReactantPairsBond()
        {
            Assert.That(ChemistryRules.MatchPair(makingWater, hydrogen, hydrogen), Is.SameAs(h2));
            Assert.That(ChemistryRules.MatchPair(makingWater, oxygen, oxygen), Is.SameAs(o2));
            Assert.That(ChemistryRules.MatchPair(makingWater, hydrogen, oxygen), Is.Null);
        }

        [Test]
        public void AtomsAreConservedAcrossTheReaction()
        {
            foreach (var element in new[] { hydrogen, oxygen })
            {
                int before = ChemistryRules.RequiredAtoms(makingWater, element);
                int after = 0;
                foreach (var product in makingWater.products)
                    after += product.count * product.molecule.CountOf(element);
                Assert.That(after, Is.EqualTo(before), element.symbol);
            }
        }

        [Test]
        public void ResultTableShowsEveryAtomConserved()
        {
            hydrogen.elementName = "Hydrogen";
            oxygen.elementName = "Oxygen";
            Assert.That(ChemistryRules.AtomCount(makingWater.products, hydrogen), Is.EqualTo(4));
            Assert.That(ChemistryRules.AtomCount(makingWater.products, oxygen), Is.EqualTo(2));
            string table = ChemistryRules.AtomTable(makingWater);
            Assert.That(table, Does.Contain("H (Hydrogen)<pos=34%>4<pos=64%>4"));
            Assert.That(table, Does.Contain("O (Oxygen)<pos=34%>2<pos=64%>2"));
            Assert.That(table, Does.Not.Contain("not equal"));
        }

        [Test]
        public void LibraryHighlightsOnlyWhatThisExperimentStartsFrom()
        {
            Assert.That(ChemistryRules.IsNeeded(makingWater, hydrogen), Is.True);
            Assert.That(ChemistryRules.IsNeeded(makingWater, water), Is.False, "water is built, never poured, here");
            Assert.That(ChemistryRules.IsProduct(makingWater, water), Is.True);

            var splitting = ScriptableObject.CreateInstance<ExperimentDefinition>();
            splitting.supply = ReactantSupply.PourLiquid;
            splitting.reactants = new[] { Amount(water, 2) };
            splitting.products = new[] { Amount(h2, 2), Amount(o2, 1) };
            Assert.That(ChemistryRules.IsNeeded(splitting, water), Is.True);
            Assert.That(ChemistryRules.IsNeeded(splitting, hydrogen), Is.False, "poured reactants need no loose atoms");
            Object.DestroyImmediate(splitting);
        }

        [Test]
        public void WeighingExperimentNeedsTheNailAndTheSolution()
        {
            var iron = Element("Fe");
            var copper = Element("Cu");
            var sulfur = Element("S");
            var fe = Molecule("Fe", iron);
            fe.state = MatterState.Solid;
            var copperSulfate = Molecule("CuSO<sub>4</sub>", copper, sulfur, oxygen, oxygen, oxygen, oxygen);
            copperSulfate.state = MatterState.Liquid;
            var ironSulfate = Molecule("FeSO<sub>4</sub>", iron, sulfur, oxygen, oxygen, oxygen, oxygen);
            var cu = Molecule("Cu", copper);
            var weighing = ScriptableObject.CreateInstance<ExperimentDefinition>();
            weighing.vessel = VesselKind.Balance;
            weighing.supply = ReactantSupply.PourLiquid;
            weighing.solidPiece = iron;
            weighing.reactants = new[] { Amount(fe, 1), Amount(copperSulfate, 1) };
            weighing.products = new[] { Amount(ironSulfate, 1), Amount(cu, 1) };

            Assert.That(weighing.NeedsNoCondition, Is.True);
            Assert.That(weighing.PouredSubstance, Is.SameAs(copperSulfate), "the liquid is poured, not the nail");
            Assert.That(ChemistryRules.IsNeeded(weighing, iron), Is.True, "the nail comes from the Elements shelf");
            Assert.That(ChemistryRules.IsNeeded(weighing, copperSulfate), Is.True);
            Assert.That(ChemistryRules.IsNeeded(weighing, oxygen), Is.False, "oxygen is inside the solution, never added");

            // Four elements: two to a row, every count equal.
            string table = ChemistryRules.AtomTable(weighing);
            Assert.That(table, Does.Contain("\nFe<pos=15%>1<pos=29%>1"));
            Assert.That(table, Does.Contain("<pos=52%>O<pos=67%>4<pos=81%>4"));
            Assert.That(table.Split('\n').Length, Is.EqualTo(3));
            Assert.That(table, Does.Not.Contain("not equal"));

            foreach (var asset in new Object[] { iron, copper, sulfur, fe, copperSulfate, ironSulfate, cu, weighing })
                Object.DestroyImmediate(asset);
        }

        [Test]
        public void NeutralisationIsPinkUntilTheEndpointThenNeutralThenAcidic()
        {
            Assert.That(TitrationCurve.PhAfter(0), Is.EqualTo(13f).Within(0.01f));
            Assert.That(TitrationCurve.PhAfter(TitrationCurve.EndpointDrops), Is.EqualTo(7f));
            Assert.That(TitrationCurve.PhAfter(TitrationCurve.EndpointDrops + 1), Is.LessThan(7f), "one drop too many is acidic");
            for (int d = 1; d <= 18; d++)
                Assert.That(TitrationCurve.PhAfter(d), Is.LessThan(TitrationCurve.PhAfter(d - 1)), $"drop {d} lowers the pH");
            // Full pink early on, fading from about drop 8, colourless at the endpoint and beyond.
            Assert.That(TitrationCurve.PinkAt(TitrationCurve.PhAfter(6)), Is.GreaterThan(0.95f));
            Assert.That(TitrationCurve.PinkAt(TitrationCurve.PhAfter(8)), Is.LessThan(0.92f));
            Assert.That(TitrationCurve.PinkAt(TitrationCurve.PhAfter(TitrationCurve.EndpointDrops)), Is.EqualTo(0f));
            Assert.That(TitrationCurve.PinkAt(TitrationCurve.PhAfter(15)), Is.EqualTo(0f));

            var indicator = Molecule("Phenolphthalein");
            var titration = ScriptableObject.CreateInstance<ExperimentDefinition>();
            titration.supply = ReactantSupply.PourLiquid;
            titration.vessel = VesselKind.Flask;
            titration.indicator = indicator;
            titration.reactants = new[] { Amount(water, 1) };
            Assert.That(ChemistryRules.IsNeeded(titration, indicator), Is.True, "the indicator is on the shelf for this one");
            Assert.That(ChemistryRules.IsNeeded(makingWater, indicator), Is.False);
            Object.DestroyImmediate(indicator);
            Object.DestroyImmediate(titration);
        }

        [Test]
        public void FormulaAndProgressReadLikeAnEquation()
        {
            Assert.That(ChemistryRules.Formula(makingWater.reactants), Is.EqualTo("2H<sub>2</sub> + O<sub>2</sub>"));
            var built = new Dictionary<MoleculeDefinition, int> { { h2, 1 } };
            Assert.That(ChemistryRules.Progress(makingWater, built),
                Is.EqualTo("H<sub>2</sub>  1/2      O<sub>2</sub>  0/1"));
        }

        [TearDown]
        public void Destroy()
        {
            foreach (var asset in new Object[] { hydrogen, oxygen, h2, o2, water, makingWater })
                Object.DestroyImmediate(asset);
        }

        private static ElementDefinition Element(string symbol)
        {
            var element = ScriptableObject.CreateInstance<ElementDefinition>();
            element.symbol = symbol;
            return element;
        }

        private static MoleculeDefinition Molecule(string formula, params ElementDefinition[] atoms)
        {
            var molecule = ScriptableObject.CreateInstance<MoleculeDefinition>();
            molecule.formula = formula;
            molecule.atoms = atoms;
            return molecule;
        }

        private static MoleculeAmount Amount(MoleculeDefinition molecule, int count)
            => new MoleculeAmount { molecule = molecule, count = count };
    }
}
