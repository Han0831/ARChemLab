using UnityEngine;

namespace ARChemLab
{
    // The physical tool a learner handles to supply a condition. One tool per kind, reused by every experiment.
    public enum ConditionTool { SparkGenerator, AlcoholLamp, PowerSupply, CatalystDropper, Lamp }

    // One entry of the reaction-conditions library: the chemistry (a condition such as "ignite") and the
    // tool that provides it in the lab (a spark generator). Conditions are logic; tools are what you handle.
    [CreateAssetMenu(menuName = "AR ChemLab/Condition")]
    public sealed class ConditionDefinition : ScriptableObject
    {
        public string displayName;
        [Tooltip("Written above the reaction arrow, e.g. ignite")]
        public string arrowLabel;
        public string toolName;
        public ConditionTool tool;
        [Tooltip("Short teaching note shown when the tool is connected.")]
        [TextArea] public string note;
        [Tooltip("Main button text once the reaction may start, e.g. Press the spark generator button")]
        public string actionPrompt;
        [Tooltip("Short hint floating over the tool, e.g. Press to spark")]
        public string toolHint;
        [Tooltip("False while the tool is still being built: shown in the library as coming soon.")]
        public bool available;
    }
}
