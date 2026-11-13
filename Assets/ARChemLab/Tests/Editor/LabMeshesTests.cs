using NUnit.Framework;
using UnityEngine;

namespace ARChemLab.Tests
{
    public sealed class LabMeshesTests
    {
        [Test]
        public void BenchSlabMatchesTheAgreedSize()
        {
            var slab = new LabMeshes.Builder().Prism(LabMeshes.RoundedRect(0.36f, 0.22f, 0.028f, 0.012f), 0.012f).ToMesh("slab");
            var size = slab.bounds.size;
            Assert.That(size.x, Is.EqualTo(0.36f).Within(1e-4f));
            Assert.That(size.y, Is.EqualTo(0.012f).Within(1e-4f));
            Assert.That(size.z, Is.EqualTo(0.22f).Within(1e-4f));
            Assert.That(slab.bounds.min.y, Is.EqualTo(0f).Within(1e-5f), "The bench sits on the real table, not inside it.");
            Object.DestroyImmediate(slab);
        }
    }
}
