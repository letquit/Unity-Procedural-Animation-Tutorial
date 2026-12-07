using NUnit.Framework;
using UnityEngine;

namespace ProceduralAnimation.Tests
{
    public class TwoBoneLegIKTests
    {
        private const float Tolerance = 0.0001f;

        [Test]
        public void ReachableTargetKeepsBothLengthsAndBendsTowardHint()
        {
            var hip = new Vector3(2f, 3f, 4f);
            var target = hip + Vector3.right * 1.8f;
            var hint = hip + Vector3.up + Vector3.forward;

            Assert.That(TwoBoneLegIK.TrySolve(hip, target, hint, 1f, 1.4f,
                out var knee, out var ankle, out _), Is.True);

            Assert.That(Vector3.Distance(ankle, target), Is.LessThan(Tolerance));
            Assert.That(Vector3.Dot(knee - hip, hint - hip), Is.GreaterThan(0f));
            Assert.That(knee.y - hip.y, Is.EqualTo(knee.z - hip.z).Within(Tolerance));
            AssertLengths(hip, knee, ankle, 1f, 1.4f);
        }

        [TestCase(9f, 1.75f, 1f, 2.75f)]
        [TestCase(0.1f, 1.75f, 1f, 0.75f)]
        [TestCase(0.1f, 1f, 1.75f, 0.75f)]
        public void UnreachableTargetClampsToNearestReachableDistance(
            float distance, float upperLength, float lowerLength, float expectedDistance)
        {
            var hip = Vector3.zero;
            Assert.That(TwoBoneLegIK.TrySolve(hip, Vector3.right * distance, Vector3.up,
                upperLength, lowerLength, out var knee, out var ankle, out _), Is.True);

            Assert.That(Vector3.Distance(ankle, Vector3.right * expectedDistance), Is.LessThan(Tolerance));
            AssertLengths(hip, knee, ankle, upperLength, lowerLength);
        }

        [Test]
        public void CoincidentTargetWithEqualLengthsFoldsWithoutAnUndefinedPlane()
        {
            Assert.That(TwoBoneLegIK.TrySolve(Vector3.zero, Vector3.zero, Vector3.zero, 1f, 1f,
                out var knee, out var ankle, out var planeNormal), Is.True);

            Assert.That(ankle, Is.EqualTo(Vector3.zero));
            Assert.That(planeNormal.magnitude, Is.EqualTo(1f).Within(Tolerance));
            AssertLengths(Vector3.zero, knee, ankle, 1f, 1f);
        }

        [Test]
        public void CollinearHintStillProducesAValidBendPlane()
        {
            var target = Vector3.down;
            Assert.That(TwoBoneLegIK.TrySolve(Vector3.zero, target, Vector3.down * 2f, 1f, 1f,
                out var knee, out var ankle, out var planeNormal), Is.True);

            Assert.That(Vector3.Distance(ankle, target), Is.LessThan(Tolerance));
            Assert.That(planeNormal.magnitude, Is.EqualTo(1f).Within(Tolerance));
            AssertLengths(Vector3.zero, knee, ankle, 1f, 1f);
        }

        private static void AssertLengths(Vector3 hip, Vector3 knee, Vector3 ankle, float upper, float lower)
        {
            Assert.That(Vector3.Distance(hip, knee), Is.EqualTo(upper).Within(Tolerance));
            Assert.That(Vector3.Distance(knee, ankle), Is.EqualTo(lower).Within(Tolerance));
        }
    }
}
