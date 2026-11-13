using UnityEngine;

namespace ARChemLab
{
    // Finds the screen roll (in quarter turns) that makes the Unity camera draw a world point where
    // ARKit's own hit test saw it. A pose reported in the landscape sensor frame while the app runs in
    // portrait draws everything rolled 90 degrees, which tilts and shifts anything placed on a surface.
    public static class CameraRollCalibration
    {
        public static Quaternion Roll(int quarterTurns) => Quaternion.Euler(0, 0, 90f * quarterTurns);

        public static int BestQuarterTurn(Vector3 cameraPosition, Quaternion rawRotation, Matrix4x4 projection,
            Vector2 screenSize, Vector3 worldPoint, Vector2 expectedScreenPoint, out float error)
        {
            int best = -1;
            error = float.PositiveInfinity;
            for (int k = 0; k < 4; k++)
            {
                if (!TryProject(cameraPosition, rawRotation * Roll(k), projection, screenSize, worldPoint, out var screen))
                    continue;
                float distance = Vector2.Distance(screen, expectedScreenPoint);
                if (distance < error)
                {
                    error = distance;
                    best = k;
                }
            }
            return best;
        }

        public static bool TryProject(Vector3 cameraPosition, Quaternion cameraRotation, Matrix4x4 projection,
            Vector2 screenSize, Vector3 worldPoint, out Vector2 screen)
        {
            // Same convention as Camera.worldToCameraMatrix: camera space looks down -Z.
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1))
                * Matrix4x4.TRS(cameraPosition, cameraRotation, Vector3.one).inverse;
            var clip = projection * view * new Vector4(worldPoint.x, worldPoint.y, worldPoint.z, 1);
            screen = default;
            if (clip.w <= 1e-5f)
                return false;
            screen = new Vector2((clip.x / clip.w + 1) * 0.5f * screenSize.x, (clip.y / clip.w + 1) * 0.5f * screenSize.y);
            return true;
        }
    }
}
