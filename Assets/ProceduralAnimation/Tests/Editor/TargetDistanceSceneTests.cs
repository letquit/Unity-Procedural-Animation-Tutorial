using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProceduralAnimation.Tests
{
    public class TargetDistanceSceneTests
    {
        [UnityTest]
        public IEnumerator DistanceLineTracksTheProjectedTargetFromTheFixedSole()
        {
            const string path = "Assets/Scenes/Step05_TargetDistance.unity";
            const float tolerance = 0.001f;
            var scene = SceneManager.GetSceneByPath(path);
            var openedForTest = !scene.isLoaded;
            if (openedForTest)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            var roots = scene.GetRootGameObjects();
            var ik = Array.Find(roots, root => root.GetComponent<TwoBoneLegIK>()).GetComponent<TwoBoneLegIK>();
            var body = ik.transform.Find("Body");
            var target = body.Find("Foot Placement Target");
            var foot = ik.transform.Find("Foot");
            var initialBody = body.position;
            var initialTarget = target.position;
            try
            {
                var line = body.GetComponent<LineRenderer>();
                Assert.That(line, Is.Not.Null, "The distance demo needs a visible line.");
                var measurement = body.GetComponent<FootTargetDistance>();
                Assert.That(measurement, Is.Not.Null);
                var sole = foot.Find("Sole Contact");
                Assert.That(sole, Is.Not.Null);
                var plantedContact = sole.position;
                Assert.That(plantedContact.y, Is.EqualTo(foot.GetComponentInChildren<Renderer>().bounds.min.y).Within(tolerance));
                Assert.That(line.useWorldSpace, Is.True);
                var initialDistance = measurement.Distance;

                for (var pose = 0; pose < 2; pose++)
                {
                    body.position = initialBody + Vector3.left * (pose * 1.49f);
                    yield return null;
                    Assert.That(Vector3.Distance(sole.position, plantedContact), Is.LessThan(tolerance));
                    Assert.That(line.enabled, Is.True);
                    Assert.That(line.positionCount, Is.EqualTo(2));
                    Assert.That(Vector3.Distance(line.GetPosition(0), plantedContact), Is.LessThan(tolerance));
                    Assert.That(Vector3.Distance(line.GetPosition(1), target.position), Is.LessThan(tolerance));
                    Assert.That(measurement.Distance, Is.EqualTo(Vector3.Distance(plantedContact, target.position)).Within(tolerance));
                }

                Assert.That(target.position.y - initialTarget.y, Is.GreaterThan(0.5f));
                Assert.That(measurement.Distance, Is.GreaterThan(initialDistance + 0.1f));
            }
            finally
            {
                body.position = initialBody;
                target.position = initialTarget;
                ik.Solve();
                if (openedForTest)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
