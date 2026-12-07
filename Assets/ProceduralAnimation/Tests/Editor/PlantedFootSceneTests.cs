using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProceduralAnimation.Tests
{
    public class PlantedFootSceneTests
    {
        [Test]
        public void MovingTheBodyBendsTheLegWithoutBreakingGroundContact()
        {
            const string path = "Assets/Scenes/Step02_PlantedFoot.unity";
            Assert.That(File.Exists(path), Is.True, "The planted-foot demo needs its own scene.");
            var scene = SceneManager.GetSceneByPath(path);
            var openedForTest = !scene.isLoaded;
            if (openedForTest)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            var roots = scene.GetRootGameObjects();
            var solver = System.Array.Find(roots, root => root.GetComponent<TwoBoneLegIK>()).GetComponent<TwoBoneLegIK>();
            var body = solver.transform.Find("Body");
            var initialBody = body.position;
            try
            {
                var hip = body.Find("Hip");
                var knee = hip.Find("Knee");
                var ankle = knee.Find("Ankle");
                var foot = solver.transform.Find("Foot");
                var footRenderer = foot.GetComponentInChildren<MeshRenderer>();
                var ground = System.Array.Find(roots, root => root.name == "Ground").GetComponent<MeshRenderer>();
                var plantedPosition = foot.position;
                var initialKnee = knee.position;
                var upperLength = Vector3.Distance(hip.position, knee.position);
                var lowerLength = Vector3.Distance(knee.position, ankle.position);

                var reachable = initialBody + new Vector3(-0.55f, -0.25f, 0.2f);
                body.position = reachable;
                solver.Solve();
                Assert.That(Vector3.Distance(body.position, reachable), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(knee.position, initialKnee), Is.GreaterThan(0.01f));
                AssertGroundContact();

                body.position += new Vector3(10f, 10f, 5f);
                solver.Solve();
                Assert.That(Vector3.Distance(hip.position, plantedPosition),
                    Is.EqualTo(upperLength + lowerLength).Within(0.001f));
                AssertGroundContact();

                body.position += plantedPosition - hip.position + Vector3.down * 5f;
                solver.Solve();
                Assert.That(hip.position.y, Is.GreaterThanOrEqualTo(plantedPosition.y - 0.001f));
                Assert.That(Vector3.Distance(hip.position, plantedPosition),
                    Is.EqualTo(Mathf.Abs(upperLength - lowerLength)).Within(0.001f));
                AssertGroundContact();

                void AssertGroundContact()
                {
                    Assert.That(Vector3.Distance(foot.position, plantedPosition), Is.LessThan(0.001f));
                    Assert.That(Vector3.Distance(ankle.position, plantedPosition), Is.LessThan(0.001f));
                    Assert.That(footRenderer.bounds.min.y, Is.EqualTo(ground.bounds.max.y).Within(0.001f));
                    Assert.That(Vector3.Distance(hip.position, knee.position), Is.EqualTo(upperLength).Within(0.001f));
                    Assert.That(Vector3.Distance(knee.position, ankle.position), Is.EqualTo(lowerLength).Within(0.001f));
                }
            }
            finally
            {
                body.position = initialBody;
                solver.Solve();
                if (openedForTest)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
