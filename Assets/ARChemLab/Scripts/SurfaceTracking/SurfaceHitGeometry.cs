using UnityEngine;

namespace ARChemLab
{
    public static class SurfaceHitGeometry
    {
        // About 25 degrees of tilt: ARKit tabletop normals are close to gravity-up.
        public const float MinUpwardDot = 0.9f;

        public static bool IsUpwardFacing(Vector3 normal)
            => Vector3.Dot(normal.normalized, Vector3.up) >= MinUpwardDot;

        public static bool IsAlignedHorizontalHit(Ray ray, Vector3 point, Vector3 normal)
        {
            if (Vector3.Dot(normal.normalized, Vector3.up) < 0.95f)
                return false;
            Vector3 offset = point - ray.origin;
            if (Vector3.Dot(offset, ray.direction) <= 0)
                return false;
            return Vector3.Cross(ray.direction.normalized, offset).magnitude <= 0.015f;
        }

        // Like Apple's focus square: face the user by following the camera's heading on the surface.
        public static Quaternion FacingRotation(Vector3 cameraForward, Vector3 surfaceNormal)
        {
            Vector3 heading = Vector3.ProjectOnPlane(cameraForward, surfaceNormal);
            if (heading.sqrMagnitude < 1e-6f)
                heading = Vector3.ProjectOnPlane(Vector3.forward, surfaceNormal);
            return Quaternion.LookRotation(heading.normalized, surfaceNormal);
        }
    }
}
