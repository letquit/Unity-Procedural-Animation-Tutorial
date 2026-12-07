using System;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProceduralAnimation.Tests
{
    public class BodyTargetSceneTests
    {
        [Test]
        public void MovingTheBodyCarriesThePlacementTargetWhileTheFootStaysPlanted()
        {
            const string path = "Assets/Scenes/Step03_BodyTarget.unity";
            const float tolerance = 0.001f;
            Assert.That(File.Exists(path), Is.True, "The body target demo needs its own scene.");
            var scene = SceneManager.GetSceneByPath(path);
            var openedForTest = !scene.isLoaded;
            if (openedForTest)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            var roots = scene.GetRootGameObjects();
            var rig = Array.Find(roots, root => root.GetComponent<TwoBoneLegIK>());
            var solver = rig.GetComponent<TwoBoneLegIK>();
            var body = rig.transform.Find("Body");
            var initialBody = body.position;
            try
            {
                var target = body.Find("Foot Placement Target");
                Assert.That(target, Is.Not.Null, "The placement target should be attached to the body.");
                var foot = rig.transform.Find("Foot");
                var ankle = body.Find("Hip/Knee/Ankle");
                var sole = foot.GetComponentInChildren<MeshRenderer>().bounds;
                var initialFoot = foot.position;
                var initialTarget = target.position;
                var initialSole = new Vector3(sole.center.x, sole.min.y, sole.center.z);
                Assert.That(Vector3.Distance(initialTarget, initialSole), Is.LessThan(tolerance));

                var movement = Vector3.left * 0.55f;
                body.position += movement;
                solver.Solve();

                Assert.That(Vector3.Distance(body.position, initialBody + movement), Is.LessThan(tolerance));
                Assert.That(Vector3.Distance(target.position, initialTarget + movement), Is.LessThan(tolerance));
                Assert.That(Vector3.Distance(foot.position, initialFoot), Is.LessThan(tolerance));
                Assert.That(Vector3.Distance(ankle.position, initialFoot), Is.LessThan(tolerance));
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
