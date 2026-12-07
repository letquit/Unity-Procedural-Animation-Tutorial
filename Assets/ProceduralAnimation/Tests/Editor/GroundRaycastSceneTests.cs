using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProceduralAnimation.Tests
{
    public class GroundRaycastSceneTests
    {
        [UnityTest]
        public IEnumerator MovingTheBodyAcrossTheMoundRaisesAndLowersTheTargetWithoutMovingTheFoot()
        {
            const string path = "Assets/Scenes/Step04_GroundRaycast.unity";
            const float tolerance = 0.001f;
            Assert.That(File.Exists(path), Is.True, "The ground raycast demo needs its own scene.");
            var scene = SceneManager.GetSceneByPath(path);
            var openedForTest = !scene.isLoaded;
            if (openedForTest)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            var roots = scene.GetRootGameObjects();
            var rig = Array.Find(roots, root => root.GetComponent<TwoBoneLegIK>()).transform;
            var body = rig.Find("Body");
            var target = body.Find("Foot Placement Target");
            var foot = rig.Find("Foot");
            var ankle = body.Find("Hip/Knee/Ankle");
            var terrain = Array.Find(roots, root => root.name == "Ground").transform;
            var mound = terrain.Find("Rounded Mound").GetComponent<Collider>();
            var initialBody = body.position;
            var initialTarget = target.position;
            var initialFoot = foot.position;
            try
            {
                var start = new Vector3(initialFoot.x, initialBody.y, mound.bounds.center.z);
                var targetOffsetX = target.position.x - body.position.x;
                start.x -= targetOffsetX;
                body.position = start;
                yield return null;
                yield return null;
                var flatHeight = target.position.y;
                Assert.That(flatHeight - terrain.position.y, Is.EqualTo(0.1f).Within(tolerance));

                body.position = start + Vector3.right * (mound.bounds.center.x - initialFoot.x);
                yield return null;
                yield return null;
                Assert.That(target.position.x, Is.EqualTo(mound.bounds.center.x).Within(tolerance));
                Assert.That(target.position.y, Is.EqualTo(mound.bounds.max.y + 0.1f).Within(tolerance));
                Assert.That(target.position.y - flatHeight, Is.GreaterThan(0.5f));
                Assert.That(Vector3.Distance(foot.position, initialFoot), Is.LessThan(tolerance));
                Assert.That(Vector3.Distance(ankle.position, initialFoot), Is.LessThan(tolerance));

                body.position = start;
                yield return null;
                yield return null;
                Assert.That(target.position.y, Is.EqualTo(flatHeight).Within(tolerance));
                Assert.That(Vector3.Distance(ankle.position, initialFoot), Is.LessThan(tolerance));
            }
            finally
            {
                body.position = initialBody;
                target.position = initialTarget;
                rig.GetComponent<TwoBoneLegIK>().Solve();
                if (openedForTest)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
