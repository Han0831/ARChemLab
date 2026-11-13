using NUnit.Framework;
using UnityEngine;

namespace ARChemLab.Tests
{
    public sealed class CameraRollCalibrationTests
    {
        // Values logged on an iPhone 15 Pro: portrait 1179x2556, ARKit pose rolled ~270 degrees.
        private static readonly Vector2 Screen = new Vector2(1179, 2556);
        private static readonly Matrix4x4 Projection = Matrix4x4.Perspective(
            2f * Mathf.Atan(1f / 1.95f) * Mathf.Rad2Deg, Screen.x / Screen.y, 0.1f, 20f);
        private static readonly Quaternion SensorPose = Quaternion.Euler(27, 331, 271);
        private static readonly Vector3 CameraPosition = new Vector3(0, 0.4f, 0);

        [Test]
        public void LandscapeSensorPoseInPortraitNeedsAQuarterTurn()
        {
            var truePose = SensorPose * CameraRollCalibration.Roll(1);
            AssertRecovers(truePose, expectedTurns: 1);
        }

        [Test]
        public void CorrectlyOrientedPoseIsLeftAlone()
        {
            AssertRecovers(SensorPose, expectedTurns: 0);
        }

        private static void AssertRecovers(Quaternion truePose, int expectedTurns)
        {
            // The aim target sits above the screen centre, like the lab's surface target.
            var aim = new Vector2(Screen.x * 0.5f, Screen.y * 0.61f);
            var ray = RayThrough(truePose, aim);
            Assert.That(new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter), Is.True);
            var tabletopHit = ray.GetPoint(enter);

            int turns = CameraRollCalibration.BestQuarterTurn(CameraPosition, SensorPose, Projection,
                Screen, tabletopHit, aim, out float error);

            Assert.That(turns, Is.EqualTo(expectedTurns));
            Assert.That(error, Is.LessThan(1f));
        }

        private static Ray RayThrough(Quaternion rotation, Vector2 screenPoint)
        {
            var ndc = new Vector2(screenPoint.x / Screen.x * 2 - 1, screenPoint.y / Screen.y * 2 - 1);
            var view = new Vector3(ndc.x / Projection.m00, ndc.y / Projection.m11, 1f);
            return new Ray(CameraPosition, rotation * view.normalized);
        }
    }
}
