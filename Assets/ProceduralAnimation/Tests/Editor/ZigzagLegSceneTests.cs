using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProceduralAnimation.Tests
{
    public class ZigzagLegSceneTests
    {
        [UnityTest]
        public IEnumerator StaggeredLegsKeepTheirOwnPlantAndReplantWhenTheBodyMoves()
        {
            const string path = "Assets/Scenes/Step07_ZigzagLegs.unity";
            const float tolerance = 0.002f;
            var scene = SceneManager.GetSceneByPath(path);
            var openedForTest = !scene.isLoaded;
            if (openedForTest)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            var draggers = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<DemoTargetDrag>()).ToArray();
            Assert.That(draggers.Length, Is.EqualTo(1));
            var body = draggers[0].transform;
            var legs = body.GetComponentsInChildren<FootReplant>();
            var solvers = body.GetComponentsInChildren<TwoBoneLegIK>();
            Assert.That(legs.Length, Is.EqualTo(4), "The reference stance has four independently planted legs.");
            Assert.That(solvers.Length, Is.EqualTo(4));

            var ground = Array.Find(scene.GetRootGameObjects(), root => root.name == "Ground").GetComponent<Collider>();
            var feet = legs.Select(leg => body.parent.Find($"Planted Feet/{leg.name}")).ToArray();
            var soles = feet.Select(foot => foot.Find("Sole Contact")).ToArray();
            var originalBody = body.position;
            var originalFeet = feet.Select(foot => foot.position).ToArray();
            var originalSoles = soles.Select(sole => sole.position).ToArray();

            try
            {
                foreach (var pair in originalSoles.OrderBy(sole => sole.z).Select((sole, i) => (sole, i)))
                    Assert.That((pair.sole.x - originalBody.x) * (pair.i % 2 == 0 ? -1f : 1f), Is.GreaterThan(0.8f));
                Assert.That(originalSoles.Select(sole => sole.z).Distinct().Count(), Is.EqualTo(4));

                body.position = originalBody + new Vector3(0.18f, 0f, 0.1f);
                yield return null;
                for (var i = 0; i < soles.Length; i++)
                    Assert.That(Vector3.Distance(soles[i].position, originalSoles[i]), Is.LessThan(tolerance));

                var movement = new Vector3(0.9f, 0f, 0.2f);
                body.position = originalBody + movement;
                yield return null;
                Assert.That(Vector3.Distance(body.position, originalBody + movement), Is.LessThan(tolerance));
                for (var i = 0; i < legs.Length; i++)
                {
                    var leg = legs[i].transform;
                    var target = leg.Find("Foot Placement Target");
                    var hip = leg.Find("Hip");
                    var knee = hip.Find("Knee");
                    var ankle = knee.Find("Ankle");
                    var side = Mathf.Sign(originalSoles[i].x - originalBody.x);
                    var downwardRay = new Ray(target.position + Vector3.up * 5f, Vector3.down);
                    Assert.That(ground.Raycast(downwardRay, out var hit, 10f), Is.True);
                    Assert.That(Vector3.Distance(soles[i].position, hit.point), Is.LessThan(tolerance));
                    Assert.That(Vector3.Distance(soles[i].position, originalSoles[i]), Is.GreaterThan(0.75f));
                    Assert.That(Vector3.Distance(ankle.position, feet[i].position), Is.LessThan(tolerance));
                    Assert.That((knee.position.x - hip.position.x) * side, Is.GreaterThan(0.25f));
                }
            }
            finally
            {
                body.position = originalBody;
                for (var i = 0; i < feet.Length; i++)
                    feet[i].position = originalFeet[i];
                foreach (var solver in solvers)
                    solver.Solve();
                if (openedForTest)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
