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
