using NUnit.Framework;
using UnityEngine;

namespace ARChemLab.Tests
{
    public sealed class DisplayProjectionTests
    {
        // iPhone 15 Pro: 1920x1440 ARKit image, ~1404 px focal length, 1179x2556 portrait screen.
        private static readonly Vector2 Focal = new Vector2(1404, 1404);
        private static readonly Vector2Int Image = new Vector2Int(1920, 1440);

        [Test]
        public void PortraitFillsScreenHeightWithTheImageWidth()
        {
            var screen = new Vector2(1179, 2556);
            float focal = DisplayProjection.ScreenFocalPixels(Focal, Image, screen);
            var projection = DisplayProjection.WithFocal(Matrix4x4.Perspective(60, screen.x / screen.y, 0.1f, 20), focal, screen);

            Assert.That(focal, Is.EqualTo(1404f * 2556f / 1920f).Within(0.5f));
            Assert.That(projection.m11, Is.EqualTo(1.46f).Within(0.01f));
            // The matrix logged on the phone (P11 1.95) was this zoomed by the 4:3 sensor aspect.
            Assert.That(1.95f / projection.m11, Is.EqualTo(4f / 3f).Within(0.01f));
        }

        [Test]
        public void LandscapeFillsScreenWidthWithTheImageWidth()
        {
            var screen = new Vector2(2556, 1179);
            Assert.That(DisplayProjection.ScreenFocalPixels(Focal, Image, screen),
                Is.EqualTo(1404f * 2556f / 1920f).Within(0.5f));
        }
    }
}
