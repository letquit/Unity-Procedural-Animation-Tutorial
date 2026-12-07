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
    public class BodyTiltTests
    {
        private const string ScenePath = "Assets/Scenes/Step10_BodyTilt.unity";
        private static readonly string[] LegNames =
            { "Leg 01 - Left", "Leg 03 - Left", "Leg 02 - Right", "Leg 04 - Right" };

        [UnityTest]
        public IEnumerator BodyBanksOnBothSidesOfTheMoundAndLevelsOnFlatGround()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var loadedForTest = !scene.isLoaded;
            if (loadedForTest)
                scene = EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));

            var runInBackground = Application.runInBackground;
            var captureDeltaTime = Time.captureDeltaTime;
            Application.runInBackground = true;
            Time.captureDeltaTime = 0.02f;
            try
            {
                yield return null;
                var roots = scene.GetRootGameObjects();
                var body = roots.SelectMany(root => root.GetComponentsInChildren<AlternatingGait>()).Single().transform;
                var target = body.parent.Find("Move Target");
                var feet = LegNames.Select(name => body.parent.Find($"Planted Feet/{name}")).ToArray();
                var soles = feet.Select(foot => foot.Find("Sole Contact")).ToArray();
                var ankles = LegNames.Select(name => body.Find($"{name}/Hip/Knee/Ankle")).ToArray();
                var ground = roots.Single(root => root.name == "Ground");
                var floor = ground.GetComponent<Collider>();
                var mound = ground.transform.Find("Rounded Mound").GetComponent<Collider>();
                var initialTarget = target.position;
                var heading = body.forward;
                var offset = body.position - soles.Aggregate(Vector3.zero, (sum, sole) => sum + sole.position) / 4f;
                Assert.That(body.right.y, Is.EqualTo(0f).Within(0.001f));

                foreach (var stop in new[] { (x: -1.45f, sign: -1), (x: -3.85f, sign: 1), (x: initialTarget.x, sign: 0) })
                {
                    target.position = new Vector3(stop.x, initialTarget.y, initialTarget.z);
                    var ready = false;
                    var heightDifference = 0f;
                    var sideToSide = Vector3.zero;
                    for (var frame = 0; frame < 300; frame++)
                    {
                        yield return null;
                        for (var i = 0; i < feet.Length; i++)
                        {
                            Assert.That(Vector3.Distance(ankles[i].position, feet[i].position), Is.LessThan(0.006f),
                                $"{LegNames[i]} detached while walking to x={stop.x}.");
                        }
                        Assert.That(Vector3.Angle(heading, body.forward), Is.LessThan(0.05f));
                        var left = (soles[0].position + soles[1].position) * 0.5f;
                        var right = (soles[2].position + soles[3].position) * 0.5f;
                        Assert.That(Vector3.Distance(body.position, (left + right) * 0.5f + offset), Is.LessThan(0.006f));
                        sideToSide = right - left;
                        heightDifference = sideToSide.y;
                        if (Mathf.Abs(body.position.x - stop.x) < 0.36f && soles.All(sole => IsGrounded(sole, floor, mound))
                            && (stop.sign == 0 ? Mathf.Abs(heightDifference) < 0.006f : heightDifference * stop.sign > 0.25f))
                        {
                            ready = true;
                            break;
                        }
                    }

                    Assert.That(ready, Is.True, $"Body {body.position:F3} did not settle at x={stop.x}, height difference {heightDifference:F3}.");
                    var crossSlope = new Vector3(sideToSide.x, heightDifference, 0f).normalized;
                    Assert.That(Vector3.Angle(body.right, crossSlope), Is.LessThan(0.5f),
                        $"Body did not align to the cross slope at x={stop.x}.");
                }
            }
            finally
            {
                Application.runInBackground = runInBackground;
                Time.captureDeltaTime = captureDeltaTime;
                if (loadedForTest && scene.isLoaded)
                    SceneManager.UnloadSceneAsync(scene);
            }
        }

        private static bool IsGrounded(Transform sole, Collider floor, Collider mound)
        {
            var ray = new Ray(sole.position + Vector3.up * 5f, Vector3.down);
            var hitFloor = floor.Raycast(ray, out var floorHit, 10f);
            var hitMound = mound.Raycast(ray, out var moundHit, hitFloor ? floorHit.distance : 10f);
            return (hitFloor || hitMound) && Mathf.Abs(sole.position.y - (hitMound ? moundHit.point.y : floorHit.point.y)) < 0.006f;
        }
    }
}
#endif
