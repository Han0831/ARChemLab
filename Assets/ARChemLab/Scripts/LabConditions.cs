using System;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // The reaction-conditions library in use: a learner drags a condition card from the tray into the AR view,
    // the matching tool follows the finger over the bench, and it snaps into the dock beside the jar when
    // dropped close enough. Which condition a reaction needs, and whether it is met, lives here.
    public sealed class LabConditions : MonoBehaviour
    {
        private const float SnapDistance = 0.07f;

        [SerializeField] private LabBench bench;
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private EquationView headerEquation;
        [SerializeField] private Material toolBody;
        [SerializeField] private Material toolButton;
        [SerializeField] private Material wire;
        [SerializeField] private TMP_FontAsset font;

        private ConditionToolObject carried;
        private bool carriedByOther;
        private Vector3 carriedAt;
        public ConditionToolObject ActiveTool { get; private set; }
        public event Action<ConditionToolObject> Connected;

        public bool IsMet(ConditionDefinition condition)
            => condition != null && ActiveTool != null && ActiveTool.IsDocked && ActiveTool.Condition == condition;

        // A card was picked up in the tray. Returns false (with a reason shown) when it cannot be used now.
        public bool BeginCarry(ConditionDefinition condition)
        {
            if (atoms.Blocked)
            {
                atoms.Say(atoms.WatchNote);
                return false;
            }
            if (!condition.available)
            {
                atoms.Say($"{condition.displayName} ({condition.toolName}) is coming soon to the conditions library.");
                return false;
            }
            if (bench == null || !bench.IsReady)
            {
                atoms.Say("Place the lab bench first, then bring in a condition tool.");
                return false;
            }
            if (atoms.Experiment != null && atoms.Experiment.NeedsNoCondition)
            {
                atoms.Say("This reaction needs no condition: it runs by itself at room temperature.");
                return false;
            }
            if (atoms.Phase != LabPhase.Building)
            {
                atoms.Say("The reaction has run. Tap Try again to set it up once more.");
                return false;
            }
            if (ActiveTool != null && ActiveTool.Condition == condition && ActiveTool.IsDocked)
            {
                atoms.Say($"The {condition.toolName} is already connected to the jar.");
                return false;
            }
            if (ActiveTool != null)
                atoms.Do(new LabAction("Undock"), () => { Undock(); return ""; }, true);
            carried = CreateTool(condition);
            if (carried == null)
                return false;
            carried.gameObject.SetActive(false); // shown once the finger leaves the tray
            return true;
        }

        // Takes the connected tool off the bench.
        public void Undock()
        {
            if (ActiveTool != null)
            {
                Destroy(ActiveTool.gameObject);
                bench.ConnectTool(false);
                bench.HideConditionTag();
            }
            ActiveTool = null;
        }

        // A shared table: which tool is being carried here, and showing one that another learner carries.
        public bool Carrying(out string condition, out Vector3 local)
        {
            bool shown = carried != null && !carriedByOther && carried.gameObject.activeSelf;
            condition = shown ? carried.Condition.name : "";
            local = shown ? carriedAt : default;
            return shown;
        }

        public void ShowCarried(ConditionDefinition condition, Vector3 local)
        {
            if (carried != null && carried.Condition != condition) StopCarried();
            if (carried == null)
            {
                carried = CreateTool(condition);
                carriedByOther = true;
            }
            if (carried != null) carried.Carry(local);
        }

        public void StopCarried()
        {
            if (carried != null && carriedByOther) Destroy(carried.gameObject);
            if (carriedByOther) carried = null;
            carriedByOther = false;
        }

        public void DockRemotely(ConditionDefinition condition)
        {
            StopCarried();
            Undock();
            var tool = CreateTool(condition);
            if (tool != null) Dock(tool);
        }

        // Finger moving: the tool hovers over the bench under it, hidden while the finger is still on the tray.
        public void Carry(Vector2 screenPosition)
        {
            if (carried == null) return;
            if (ScreenInput.IsOverUI(screenPosition) || !TryHitBench(screenPosition, out var local))
            {
                carried.gameObject.SetActive(false);
                return;
            }
            carriedAt = local;
            carried.Carry(local);
        }

        // Finger lifted: dock beside the jar if close enough, otherwise put the tool back in the library.
        public void Drop(Vector2 screenPosition)
        {
            if (carried == null) return;
            var tool = carried;
            carried = null;
            var local = Vector3.zero;
            bool onBench = !atoms.Blocked && !ScreenInput.IsOverUI(screenPosition) && TryHitBench(screenPosition, out local);
            if (!onBench || Vector3.Distance(Flat(local), Flat(LabBench.ToolDock)) > SnapDistance)
            {
                Destroy(tool.gameObject);
                if (onBench)
                    atoms.Say($"The {tool.Condition.toolName} connects to the reaction vessel: drop it right next to it.");
                return;
            }
            atoms.Do(new LabAction("Dock", tool.Condition.name), () => { Dock(tool); return ""; }, true);
        }

        private void Dock(ConditionToolObject tool)
        {
            tool.Dock();
            ActiveTool = tool;
            // The tool brings its own parts into the jar: the spark generator's electrodes rise from the base.
            bench.ConnectTool(true);
            bench.ShowConditionTag(tool.Condition.arrowLabel, tool.Condition.note);
            var experiment = atoms.Experiment;
            bool needed = experiment != null && experiment.requiredCondition == tool.Condition;
            if (headerEquation != null)
                headerEquation.SetConditionMet(needed);
            // No spoilers for a wrong choice: say what the tool does and let the learner try it.
            atoms.Say(needed
                ? $"{tool.Condition.toolName} connected. {tool.Condition.note}"
                : $"{tool.Condition.toolName} connected. It provides: {tool.Condition.arrowLabel}. Press its button to try it.");
            Connected?.Invoke(tool);
        }

        // A wrong condition was tried: point the learner at the condition the equation asks for.
        public void FlashRequiredCondition()
        {
            if (headerEquation != null)
                headerEquation.FlashCondition();
        }

        public void ResetTools()
        {
            if (carried != null) Destroy(carried.gameObject);
            if (ActiveTool != null) Destroy(ActiveTool.gameObject);
            carried = null;
            carriedByOther = false;
            ActiveTool = null;
            if (bench != null)
            {
                bench.HideConditionTag();
                bench.ConnectTool(false);
            }
            if (headerEquation != null) headerEquation.SetConditionMet(false);
        }

        private ConditionToolObject CreateTool(ConditionDefinition condition)
        {
            switch (condition.tool)
            {
                case ConditionTool.SparkGenerator:
                    return BoxTool.Create(condition, bench, toolBody, toolButton, wire, font, BoxToolStyle.SparkGenerator);
                case ConditionTool.PowerSupply:
                    return BoxTool.Create(condition, bench, toolBody, toolButton, wire, font, BoxToolStyle.PowerSupply);
                case ConditionTool.CatalystDropper:
                    return CatalystTool.Create(condition, bench, bench.JarGlass, bench.Water, font);
                default:
                    atoms.Say($"The {condition.toolName} is not built yet.");
                    return null;
            }
        }

        private bool TryHitBench(Vector2 screenPosition, out Vector3 local)
        {
            local = default;
            var cam = Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screenPosition);
            var top = new Plane(bench.transform.up, bench.transform.TransformPoint(Vector3.up * LabBench.Thickness));
            if (!top.Raycast(ray, out float enter) || enter > 3f) return false;
            local = bench.transform.InverseTransformPoint(ray.GetPoint(enter));
            local.y = LabBench.Thickness;
            return true;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
