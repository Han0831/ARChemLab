using UnityEngine;
using UnityEngine.Rendering;

namespace ARChemLab
{
    // URP's Rendering Debugger enables EnhancedTouch in development builds, which logs
    // "'InputUpdateType.None' is not a valid update mask" and "Already added touchscreen" on iOS.
    // The lab does not use that debugger, so keep it off before the scene loads.
    public static class RenderingDebuggerOff
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Disable() => DebugManager.instance.enableRuntimeUI = false;
    }
}
