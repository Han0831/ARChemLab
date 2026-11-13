using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace ARChemLab.Tests
{
    public sealed class SurfaceStabilityFilterTests
    {
        private readonly TrackableId first = new TrackableId(1, 1);
        private readonly TrackableId second = new TrackableId(2, 2);

        [Test]
        public void FirstDetectionWaitsForStableDwell()
        {
            var filter = new SurfaceStabilityFilter();
            Assert.That(filter.Observe(first, Vector3.zero, 0), Is.False);
            Assert.That(filter.Observe(first, new Vector3(0.01f, 0, 0), 0.4f), Is.False);
            Assert.That(filter.Observe(first, new Vector3(0.02f, 0, 0), 0.7f), Is.True);
        }

        [Test]
        public void SwitchingBetweenDetectedPlanesNeverReportsReady()
        {
            var filter = new SurfaceStabilityFilter();
            for (int i = 0; i < 20; i++)
                Assert.That(filter.Observe(i % 2 == 0 ? first : second, Vector3.zero, i * 0.2f), Is.False);
        }

        [Test]
        public void SlowCumulativeDriftResetsTheDwell()
        {
            var filter = new SurfaceStabilityFilter();
            filter.Observe(first, Vector3.zero, 0);
            filter.Observe(first, new Vector3(0.02f, 0, 0), 0.3f);
            Assert.That(filter.Observe(first, new Vector3(0.04f, 0, 0), 0.7f), Is.False);
            Assert.That(filter.Observe(first, new Vector3(0.04f, 0, 0), 1.4f), Is.True);
        }

        [Test]
        public void HandheldJitterKeepsCandidateVisibleEvenWhenNotReady()
        {
            var filter = new SurfaceStabilityFilter();
            for (int i = 0; i < 20; i++)
            {
                bool ready = filter.Observe(first, new Vector3(i % 2 == 0 ? 0 : 0.05f, 0, 0), i * 0.1f);
                Assert.That(ready, Is.False);
                Assert.That(filter.HasCandidate, Is.True, "A real hit must remain visible during handheld jitter.");
            }
            filter.Reset();
            Assert.That(filter.HasCandidate, Is.False, "A lost hit must hide the indicator.");
        }

        [Test]
        public void OnlyUpwardFacingSurfacesCountAsTabletops()
        {
            Assert.That(SurfaceHitGeometry.IsUpwardFacing(Vector3.up), Is.True);
            Assert.That(SurfaceHitGeometry.IsUpwardFacing(Quaternion.Euler(15, 0, 0) * Vector3.up), Is.True);
            Assert.That(SurfaceHitGeometry.IsUpwardFacing(Vector3.forward), Is.False, "Walls are vertical.");
            Assert.That(SurfaceHitGeometry.IsUpwardFacing(Vector3.down), Is.False, "Ceilings face down.");
        }

        [Test]
        public void FocusRingLiesFlatAndFacesTheUser()
        {
            var rotation = SurfaceHitGeometry.FacingRotation(new Vector3(0.3f, -0.8f, 0.5f), Vector3.up);
            Assert.That(Vector3.Dot(rotation * Vector3.up, Vector3.up), Is.EqualTo(1).Within(1e-4f));
            Assert.That((rotation * Vector3.forward).y, Is.EqualTo(0).Within(1e-4f));
            var straightDown = SurfaceHitGeometry.FacingRotation(Vector3.down, Vector3.up);
            Assert.That(Vector3.Dot(straightDown * Vector3.up, Vector3.up), Is.EqualTo(1).Within(1e-4f));
        }

        [Test]
        public void VerticalSurfaceCannotBeAcceptedAsTabletop()
        {
            var ray = new Ray(new Vector3(0, 1, -1), new Vector3(0, -1, 1));
            Assert.That(SurfaceHitGeometry.IsAlignedHorizontalHit(ray, Vector3.zero, Vector3.forward), Is.False);
            Assert.That(SurfaceHitGeometry.IsAlignedHorizontalHit(ray, Vector3.zero, Vector3.up), Is.True);
        }

        [Test]
        public void HorizontalHitAwayFromTargetIsRejected()
        {
            var ray = new Ray(new Vector3(0, 1, -1), new Vector3(0, -1, 1));
            Assert.That(SurfaceHitGeometry.IsAlignedHorizontalHit(ray, new Vector3(0.3f, 0, 0), Vector3.up), Is.False);
            Assert.That(SurfaceHitGeometry.IsAlignedHorizontalHit(ray, new Vector3(0, 2, -2), Vector3.up), Is.False);
        }

        [Test]
        public void LostTrackingRequiresANewDwell()
        {
            var filter = new SurfaceStabilityFilter();
            filter.Observe(first, Vector3.zero, 0);
            Assert.That(filter.Observe(first, Vector3.zero, 1), Is.True);
            filter.Reset();
            Assert.That(filter.Observe(first, Vector3.zero, 2), Is.False);
        }
    }
}
