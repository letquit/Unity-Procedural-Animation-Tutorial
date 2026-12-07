using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProceduralAnimation.Tests
{
    public class FootReplantSceneTests
    {
        [UnityTest]
        public IEnumerator MovingTheBodyReplantsTheSoleOnlyBeyondTheThresholdAndWithGround()
        {
            const string path = "Assets/Scenes/Step06_FootReplant.unity";
            const float tolerance = 0.001f;
            var scene = SceneManager.GetSceneByPath(path);
            var openedForTest = !scene.isLoaded;
            if (openedForTest)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            var roots = scene.GetRootGameObjects();
            var rig = Array.Find(roots, root => root.GetComponent<TwoBoneLegIK>()).transform;
            var body = rig.Find("Body");
            var ankle = body.Find("Hip/Knee/Ankle");
            var line = body.GetComponent<LineRenderer>();
            var target = body.Find("Foot Placement Target");
            var foot = rig.Find("Foot");
            var sole = foot.Find("Sole Contact");
            var ground = Array.Find(roots, root => root.name == "Ground");
            var plane = ground.GetComponent<Collider>();
            var mound = ground.transform.Find("Rounded Mound").GetComponent<Collider>();
            var initialBody = body.position;
            var initialTarget = target.position;
            var initialFoot = foot.position;
            var plantedContact = sole.position;

            try
            {
                body.position = initialBody + Vector3.left * 0.18f;
                yield return null;
                Assert.That(Vector3.Distance(sole.position, plantedContact), Is.LessThan(tolerance));

                var bodyOverMound = initialBody + Vector3.left * 1.49f;
                plane.enabled = mound.enabled = false;
                body.position = bodyOverMound;
                yield return null;
                Assert.That(Vector3.Distance(target.position, plantedContact), Is.GreaterThan(0.75f));
                Assert.That(Vector3.Distance(sole.position, plantedContact), Is.LessThan(tolerance),
                    "A red marker without a surface hit should not move the foot.");

                plane.enabled = mound.enabled = true;
                body.position = bodyOverMound;
                yield return null;
                var down = new Ray(new Vector3(target.position.x, 5f, target.position.z), Vector3.down);
                Assert.That(mound.Raycast(down, out var hit, 10f), Is.True);
                Assert.That(hit.point.y - plantedContact.y, Is.GreaterThan(0.5f));
                for (var frame = 0; frame < 3; frame++)
                {
                    Assert.That(Vector3.Distance(sole.position, hit.point), Is.LessThan(tolerance),
                        "Beyond the threshold, the sole should land on the mound under the red marker.");
                    Assert.That(Vector3.Distance(ankle.position, foot.position), Is.LessThan(tolerance));
                    Assert.That(Vector3.Distance(line.GetPosition(0), sole.position), Is.LessThan(tolerance));
                    yield return null;
                }
            }
            finally
            {
                plane.enabled = mound.enabled = true;
                body.position = initialBody;
                target.position = initialTarget;
                foot.position = initialFoot;
                rig.GetComponent<TwoBoneLegIK>().Solve();
                if (openedForTest)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
