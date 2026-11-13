using System.Collections.Generic;
using System.Text;

namespace ARChemLab
{
    // Everything the lab needs to know is derived from the chosen experiment, so a new experiment
    // needs new data, not new code.
    public static class ChemistryRules
    {
        // Atoms of one element the learner must bring in to build every reactant (e.g. 2H2 + O2 -> H: 4, O: 2).
        public static int RequiredAtoms(ExperimentDefinition experiment, ElementDefinition element)
        {
            int total = 0;
            foreach (var reactant in experiment.reactants)
                total += reactant.count * reactant.molecule.CountOf(element);
            return total;
        }

        // Atoms of one element on one side of the equation, e.g. products 2H2O -> H: 4.
        public static int AtomCount(MoleculeAmount[] side, ElementDefinition element)
        {
            int total = 0;
            foreach (var amount in side)
                total += amount.count * amount.molecule.CountOf(element);
            return total;
        }

        // Rich-text table comparing atoms before and after, for the result card.
        public static string AtomTable(ExperimentDefinition experiment)
        {
            var text = new StringBuilder("<color=#9AB0BA>Atom<pos=34%>Before<pos=64%>After</color>");
            foreach (var element in Elements(experiment))
            {
                int before = AtomCount(experiment.reactants, element);
                int after = AtomCount(experiment.products, element);
                text.Append('\n').Append(element.symbol).Append(" (").Append(element.elementName).Append(')')
                    .Append("<pos=34%>").Append(before).Append("<pos=64%>").Append(after)
                    .Append(before == after ? "  <color=#82EBC4>equal</color>" : "  <color=#FF9A7A>not equal</color>");
            }
            return text.ToString();
        }

        public static List<ElementDefinition> Elements(ExperimentDefinition experiment)
        {
            var elements = new List<ElementDefinition>();
            foreach (var reactant in experiment.reactants)
                foreach (var atom in reactant.molecule.atoms)
                    if (!elements.Contains(atom)) elements.Add(atom);
            return elements;
        }

        // The reactant that two atoms make together, or null when this experiment has no such molecule.
        public static MoleculeDefinition MatchPair(ExperimentDefinition experiment, ElementDefinition a, ElementDefinition b)
        {
            foreach (var reactant in experiment.reactants)
            {
                var atoms = reactant.molecule.atoms;
                if (atoms.Length == 2 && ((atoms[0] == a && atoms[1] == b) || (atoms[0] == b && atoms[1] == a)))
                    return reactant.molecule;
            }
            return null;
        }

        public static int Needed(ExperimentDefinition experiment, MoleculeDefinition molecule)
        {
            foreach (var reactant in experiment.reactants)
                if (reactant.molecule == molecule) return reactant.count;
            return 0;
        }

        // "2H<sub>2</sub> + O<sub>2</sub>": coefficients of 1 are left out, as in an equation.
        public static string Formula(MoleculeAmount[] amounts)
        {
            var text = new StringBuilder();
            foreach (var amount in amounts)
            {
                if (text.Length > 0) text.Append(" + ");
                if (amount.count != 1) text.Append(amount.count);
                text.Append(amount.molecule.formula);
            }
            return text.ToString();
        }

        // "H<sub>2</sub> 1/2   O<sub>2</sub> 0/1"
        public static string Progress(ExperimentDefinition experiment, IReadOnlyDictionary<MoleculeDefinition, int> built)
        {
            var text = new StringBuilder();
            foreach (var reactant in experiment.reactants)
            {
                if (text.Length > 0) text.Append("      ");
                built.TryGetValue(reactant.molecule, out int count);
                text.Append(reactant.molecule.formula).Append("  ").Append(count).Append('/').Append(reactant.count);
            }
            return text.ToString();
        }
    }
}
