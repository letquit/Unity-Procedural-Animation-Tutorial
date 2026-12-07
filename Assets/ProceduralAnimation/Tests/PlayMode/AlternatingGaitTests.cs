#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProceduralAnimation.Tests
{
    public class AlternatingGaitTests
    {
        // Indices follow the two diagonal pairs, rather than the order in the hierarchy.
        private static readonly string[] LegNames =
            { "Leg 01 - Left", "Leg 04 - Right", "Leg 02 - Right", "Leg 03 - Left" };
        private static readonly Vector3 Drag = new Vector3(0.9f, 0f, 0.2f);
        private const float Tolerance = 0.003f;
        private Scene scene;
        private bool loadedForTest;
        private Transform body;
        private Transform[] feet;
        private Transform[] soles;
        private Transform[] ankles;
        private Collider mound;
        private bool moundWasEnabled;
        private Vector3 originalBodyPosition;
        private Vector3[] originalFootPositions;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            const string path = "Assets/Scenes/Step08_AlternatingGait.unity";
            scene = SceneManager.GetSceneByPath(path);
            loadedForTest = !scene.isLoaded;
            if (loadedForTest)
                scene = EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;

            body = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DemoTargetDrag>())
                .Single().transform;
            feet = LegNames.Select(name => body.parent.Find($"Planted Feet/{name}")).ToArray();
            soles = feet.Select(foot => foot.Find("Sole Contact")).ToArray();
            ankles = LegNames.Select(name => body.Find($"{name}/Hip/Knee/Ankle")).ToArray();

            // These assertions expect a flat, symmetric stance even if the demo was saved mid-walk.
            var ground = scene.GetRootGameObjects().Single(root => root.name == "Ground");
            mound = ground.transform.Find("Rounded Mound").GetComponent<Collider>();
            moundWasEnabled = mound.enabled;
            originalBodyPosition = body.position;
            originalFootPositions = feet.Select(foot => foot.position).ToArray();
            mound.enabled = false;
            var gait = body.GetComponent<AlternatingGait>();
            gait.enabled = false;
            body.position = new Vector3(0f, 2.05f, 0f);
            for (var i = 0; i < feet.Length; i++)
            {
                var target = body.Find($"{LegNames[i]}/Foot Placement Target").position;
                var floor = new Vector3(target.x, ground.transform.position.y, target.z);
                feet[i].position += floor - soles[i].position;
            }
            gait.enabled = true;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (loadedForTest && scene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(scene);
            else if (body && originalFootPositions != null)
            {
                var gait = body.GetComponent<AlternatingGait>();
                gait.enabled = false;
                body.position = originalBodyPosition;
                for (var i = 0; i < feet.Length; i++)
                    feet[i].position = originalFootPositions[i];
                mound.enabled = moundWasEnabled;
                gait.enabled = true;
            }
        }

        [UnityTest]
        public IEnumerator WhenAllLegsNeedToMoveThePairsSwingOneAfterTheOther()
        {
            var start = soles.Select(sole => sole.position).ToArray();
            body.position += Drag;
            var firstPair = -1;
            var sawSecondPair = false;
            var deadline = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                var firstAirborne = soles[0].position.y > start[0].y + 0.02f;
                var secondAirborne = soles[2].position.y > start[2].y + 0.02f;
                Assert.That(firstAirborne && secondAirborne, Is.False, "Both pairs lifted together.");
                if (!firstAirborne && !secondAirborne)
                    continue;

                var swingingPair = firstAirborne ? 0 : 2;
                var supportingPair = 2 - swingingPair;
                if (firstPair < 0)
                    firstPair = swingingPair;
                var supportOffset = firstPair == swingingPair ? Vector3.zero : Drag;
                Assert.That(soles[swingingPair + 1].position.y - start[swingingPair + 1].y,
                    Is.EqualTo(soles[swingingPair].position.y - start[swingingPair].y).Within(Tolerance));
                for (var i = supportingPair; i < supportingPair + 2; i++)
                {
                    Assert.That(Vector3.Distance(soles[i].position, start[i] + supportOffset), Is.LessThan(Tolerance));
                    Assert.That(Vector3.Distance(ankles[i].position, feet[i].position), Is.LessThan(Tolerance));
                }

                sawSecondPair |= firstPair != swingingPair;
                if (sawSecondPair)
                    break;
            }

            Assert.That(firstPair, Is.GreaterThanOrEqualTo(0), "The first pair did not show a visible swing.");
            Assert.That(sawSecondPair, Is.True, "The other pair did not take its turn after touchdown.");
            while (Time.realtimeSinceStartup < deadline
                   && soles.Where((sole, i) => Vector3.Distance(sole.position, start[i] + Drag) >= Tolerance).Any())
                yield return null;

            for (var i = 0; i < soles.Length; i++)
            {
                Assert.That(Vector3.Distance(soles[i].position, start[i] + Drag), Is.LessThan(Tolerance));
                Assert.That(Vector3.Distance(ankles[i].position, feet[i].position), Is.LessThan(Tolerance));
            }
        }

        [UnityTest]
        public IEnumerator OneAirborneSupportFootPreventsTheOppositePairFromStarting()
        {
            var start = soles.Select(sole => sole.position).ToArray();
            body.position += Drag;
            feet[2].position += Drag + Vector3.up * 0.2f;
            feet[3].position += Drag;
            for (var frame = 0; frame < 5; frame++)
            {
                yield return null;
                Assert.That(Vector3.Distance(soles[0].position, start[0]), Is.LessThan(Tolerance));
                Assert.That(Vector3.Distance(soles[1].position, start[1]), Is.LessThan(Tolerance));
            }

            feet[2].position -= Vector3.up * 0.2f;
            var deadline = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < deadline && soles[0].position.y <= start[0].y + 0.02f)
                yield return null;
            Assert.That(soles[0].position.y, Is.GreaterThan(start[0].y + 0.02f));
        }
    }
}
#endif
