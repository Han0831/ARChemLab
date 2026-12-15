using UnityEngine;
using UnityEngine.UI;

namespace ARChemLab
{
    // Phones and tablets. The canvas is 1080 units wide on a phone; on a wider screen (an iPad, about 3:4) it
    // is sized by its height instead, so the panels keep a phone's proportions rather than growing to fill the
    // width and squeezing the camera view. The lab's panels sit in a 1080-wide column in the middle; the
    // full-screen pages stretch across the whole screen.
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class ScreenFit : MonoBehaviour
    {
        // Taller than this (height / width) counts as a phone.
        public const float PhoneAspect = 1.75f;
        private CanvasScaler scaler;
        private Vector2 size;

        public static bool IsTablet(float width, float height) => width > 0f && height / width < PhoneAspect;

        private void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
            Fit();
        }

        private void Update()
        {
            if (Screen.width != size.x || Screen.height != size.y) Fit();
        }

        private void Fit()
        {
            size = new Vector2(Screen.width, Screen.height);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = IsTablet(size.x, size.y) ? 1f : 0f;
        }
    }
}
