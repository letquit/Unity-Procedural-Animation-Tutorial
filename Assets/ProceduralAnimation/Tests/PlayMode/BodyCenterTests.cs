#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProceduralAnimation.Tests
{
    public class BodyCenterTests
    {
        private const string ScenePath = "Assets/Scenes/Step09_BodyCenter.unity";
        private const float Tolerance = 0.006f;
        private static readonly string[] LegNames =
            { "Leg 01 - Left", "Leg 04 - Right", "Leg 02 - Right", "Leg 03 - Left" };

        [UnityTest]
        public IEnumerator DraggingOverTheMoundMovesTheBodyWithTheFeet()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var loadedForTest = !scene.isLoaded;
            if (loadedForTest)
                scene = EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;

            var settings = InputSystem.settings;
            var backgroundBehavior = settings.backgroundBehavior;
            var editorInputBehavior = settings.editorInputBehaviorInPlayMode;
            var runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var roots = scene.GetRootGameObjects();
                var body = roots.SelectMany(root => root.GetComponentsInChildren<AlternatingGait>()).Single().transform;
                var moveTarget = body.parent.Find("Move Target");
                Assert.That(moveTarget, Is.Not.Null, "Drag needs a target independent of the body pose.");

                var feet = LegNames.Select(name => body.parent.Find($"Planted Feet/{name}")).ToArray();
                var soles = feet.Select(foot => foot.Find("Sole Contact")).ToArray();
                var ankles = LegNames.Select(name => body.Find($"{name}/Hip/Knee/Ankle")).ToArray();
                var ground = roots.Single(root => root.name == "Ground");
                var mound = ground.transform.Find("Rounded Mound").GetComponent<Collider>();
                var floor = ground.GetComponent<Collider>();
                var camera = roots.Select(root => root.GetComponent<Camera>()).Single(component => component);
                var initialBody = body.position;
                var initialTarget = moveTarget.position;
                var offset = initialBody - Mean(soles);
                Assert.That(soles.Max(sole => sole.position.y) - soles.Min(sole => sole.position.y), Is.LessThan(Tolerance));

                var meshCenter = body.Find("Body Mesh").GetComponent<Renderer>().bounds.center;
                var delta = mound.transform.position - initialTarget;
                delta.y = 0f;
                Vector2 start = camera.WorldToScreenPoint(meshCenter);
                Vector2 end = camera.WorldToScreenPoint(meshCenter + delta);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = start });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = start }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = end }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = end });
                Assert.That(Vector3.Distance(moveTarget.position, initialTarget + delta), Is.LessThan(Tolerance));

                var sawEachPairSwing = new bool[2];
                var sawMixedFootholdHeights = false;
                var deadline = Time.realtimeSinceStartup + 8f;
                while (Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    var grounded = new bool[4];
                    for (var i = 0; i < soles.Length; i++)
                    {
                        var sole = soles[i].position;
                        var ray = new Ray(sole + Vector3.up * 5f, Vector3.down);
                        var hitFloor = floor.Raycast(ray, out var hit, 10f);
                        var hitMound = mound.Raycast(ray, out var moundHit, hitFloor ? hit.distance : 10f);
                        if (hitMound)
                            hit = moundHit;
                        var surface = hitFloor || hitMound;
                        Assert.That(surface, Is.True);
                        Assert.That(sole.y, Is.GreaterThanOrEqualTo(hit.point.y - Tolerance));
                        grounded[i] = Mathf.Abs(sole.y - hit.point.y) < 0.012f;
                        Assert.That(Vector3.Distance(ankles[i].position, feet[i].position), Is.LessThan(Tolerance), LegNames[i]);
                    }

                    var pairAInAir = !grounded[0] || !grounded[1];
                    var pairBInAir = !grounded[2] || !grounded[3];
                    Assert.That(pairAInAir && pairBInAir, Is.False,
                        $"Neither pair is grounded. Body: {body.position:F3}, soles: {string.Join(", ", soles.Select(sole => sole.position.ToString("F4")))}");
                    sawEachPairSwing[0] |= pairAInAir;
                    sawEachPairSwing[1] |= pairBInAir;
                    sawMixedFootholdHeights |= grounded.All(value => value)
                        && soles.Max(sole => sole.position.y) - soles.Min(sole => sole.position.y) > 0.15f;
                    Assert.That(Vector3.Distance(body.position, Mean(soles) + offset), Is.LessThan(Tolerance));

                    if (grounded.All(value => value) && soles.All(sole => sole.position.y > 0.16f)
                        && Vector3.ProjectOnPlane(body.position - moveTarget.position, Vector3.up).magnitude < 0.25f)
                        break;
                }

                Assert.That(sawEachPairSwing, Is.All.True);
                Assert.That(sawMixedFootholdHeights, Is.True);
                Assert.That(body.position.y, Is.GreaterThan(initialBody.y + 0.25f));
                Assert.That(soles.Min(sole => sole.position.y), Is.GreaterThan(0.16f),
                    $"Body: {body.position:F3}, soles: {string.Join(", ", soles.Select(sole => sole.position.ToString("F4")))}");
                Assert.That(Vector3.ProjectOnPlane(body.position - moveTarget.position, Vector3.up).magnitude, Is.LessThan(0.25f));
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                settings.backgroundBehavior = backgroundBehavior;
                settings.editorInputBehaviorInPlayMode = editorInputBehavior;
                Application.runInBackground = runInBackground;
                if (loadedForTest && scene.isLoaded)
                    SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator RapidDirectionChangesPreserveFootContactAndCompleteEachStep()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var loadedForTest = !scene.isLoaded;
            if (loadedForTest)
                scene = EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;

            var runInBackground = Application.runInBackground;
            var captureDeltaTime = Time.captureDeltaTime;
            Application.runInBackground = true;
            Time.captureDeltaTime = 0.02f;
            try
            {
                var roots = scene.GetRootGameObjects();
                var body = roots.SelectMany(root => root.GetComponentsInChildren<AlternatingGait>()).Single().transform;
                var moveTarget = body.parent.Find("Move Target");
                var feet = LegNames.Select(name => body.parent.Find($"Planted Feet/{name}")).ToArray();
                var soles = feet.Select(foot => foot.Find("Sole Contact")).ToArray();
                var ankles = LegNames.Select(name => body.Find($"{name}/Hip/Knee/Ankle")).ToArray();
                var ground = roots.Single(root => root.name == "Ground");
                var floor = ground.GetComponent<Collider>();
                var mound = ground.transform.Find("Rounded Mound").GetComponent<Collider>();
                var offset = body.position - Mean(soles);

                foreach (var x in new[] { 0.25f, 4.05f, 0.25f })
                {
                    moveTarget.position = new Vector3(x, moveTarget.position.y, moveTarget.position.z);
                    var started = false;
                    var landed = false;
                    for (var frame = 0; frame < 60 && !landed; frame++)
                    {
                        yield return null;
                        var grounded = new bool[4];
                        for (var i = 0; i < soles.Length; i++)
                        {
                            var sole = soles[i].position;
                            var ray = new Ray(sole + Vector3.up * 5f, Vector3.down);
                            var hitFloor = floor.Raycast(ray, out var hit, 10f);
                            var hitMound = mound.Raycast(ray, out var moundHit, hitFloor ? hit.distance : 10f);
                            Assert.That(hitFloor || hitMound, Is.True);
                            grounded[i] = Mathf.Abs(sole.y - (hitMound ? moundHit.point.y : hit.point.y)) < 0.012f;
                            Assert.That(Vector3.Distance(ankles[i].position, feet[i].position), Is.LessThan(Tolerance),
                                $"{LegNames[i]} lost contact with its foot target during the step toward x={x}.");
                        }

                        Assert.That((grounded[0] && grounded[1]) || (grounded[2] && grounded[3]), Is.True);
                        Assert.That(Vector3.Distance(body.position, Mean(soles) + offset), Is.LessThan(Tolerance));
                        var allGrounded = grounded.All(value => value);
                        started |= !allGrounded;
                        landed = started && allGrounded;
                    }

                    Assert.That(landed, Is.True, $"The step toward x={x} did not finish.");
                }
            }
            finally
            {
                Time.captureDeltaTime = captureDeltaTime;
                Application.runInBackground = runInBackground;
                if (loadedForTest && scene.isLoaded)
                    SceneManager.UnloadSceneAsync(scene);
            }
        }

        private static Vector3 Mean(Transform[] soles)
        {
            return soles.Aggregate(Vector3.zero, (sum, sole) => sum + sole.position) / soles.Length;
        }
    }
}
#endif
