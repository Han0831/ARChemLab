using UnityEngine;

namespace ARChemLab
{
    // Builds the render projection from ARKit's camera intrinsics for the orientation the screen really has.
    // The camera image is landscape (e.g. 1920x1440) and is shown aspect-filled. Computing it for landscape
    // while the app is portrait zooms the virtual layer by 4:3, so placed objects slide as the phone moves.
    public static class DisplayProjection
    {
        public static float ScreenFocalPixels(Vector2 focalLength, Vector2Int imageResolution, Vector2 screenSize)
        {
            bool portrait = screenSize.y > screenSize.x;
            float imageWidth = portrait ? imageResolution.y : imageResolution.x;
            float imageHeight = portrait ? imageResolution.x : imageResolution.y;
            float fill = Mathf.Max(screenSize.x / imageWidth, screenSize.y / imageHeight);
            return (focalLength.x + focalLength.y) * 0.5f * fill;
        }

        public static Matrix4x4 WithFocal(Matrix4x4 projection, float focalPixels, Vector2 screenSize)
        {
            projection.m00 = 2f * focalPixels / screenSize.x;
            projection.m11 = 2f * focalPixels / screenSize.y;
            // The principal point sits within a few pixels of the image centre.
            projection.m02 = 0f;
            projection.m12 = 0f;
            return projection;
        }
    }
}
