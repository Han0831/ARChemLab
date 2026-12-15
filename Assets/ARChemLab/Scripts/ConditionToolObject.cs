using UnityEngine;

namespace ARChemLab
{
    // A tool from the conditions library, standing on the bench. Every tool is dragged in from the library,
    // snaps into its dock beside the reaction vessel, and then supplies its condition when the learner
    // operates it. New tools (alcohol lamp, power supply, ...) implement the same contract.
    public abstract class ConditionToolObject : MonoBehaviour
    {
        public ConditionDefinition Condition { get; protected set; }
        public bool IsDocked { get; protected set; }
        // What the learner presses to apply the condition.
        public abstract Collider Control { get; }

        // Bench-local position while carried by a finger (not yet docked).
        public abstract void Carry(Vector3 benchLocal);
        public abstract void Dock();
        // Pulses and shows its "press" hint while the reaction may be started.
        public abstract void SetReady(bool ready);
        // The learner operates the tool (presses the button, lights the lamp, ...).
        public abstract void Operate();
        // Operated, but this is the wrong condition: the tool shakes, flashes red and switches itself off.
        public abstract void Reject();
    }
}
