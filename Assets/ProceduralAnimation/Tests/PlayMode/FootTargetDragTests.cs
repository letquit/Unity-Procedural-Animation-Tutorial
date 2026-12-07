#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProceduralAnimation.Tests
{
    public class FootTargetDragTests
    {
        [UnityTest]
        public IEnumerator DraggingTheBottomCuboidMovesTheAnkleAndPreservesLengths() =>
            CheckDrag("Assets/Scenes/Step01_LegIK.unity", false);

        [UnityTest]
        public IEnumerator DraggingTheRedBodyKeepsTheFootPlanted() =>
            CheckDrag("Assets/Scenes/Step02_PlantedFoot.unity", true);

        [UnityTest]
        public IEnumerator DraggingAcrossTheMoundRaisesTheTargetWithTheFootStillPlanted() =>
            CheckDrag("Assets/Scenes/Step04_GroundRaycast.unity", true, true);

        [UnityTest]
        public IEnumerator DraggingTheBodyUpdatesTheFootDistanceLine() =>
            CheckDrag("Assets/Scenes/Step05_TargetDistance.unity", true, true, true);

        [UnityTest]
        public IEnumerator DraggingFarEnoughReplantsTheFootOnTheMound() =>
            CheckDrag("Assets/Scenes/Step06_FootReplant.unity", true, true, true, true);

        private static IEnumerator CheckDrag(string scenePath, bool planted, bool projectsTarget = false,
            bool measuresDistance = false, bool replantsFoot = false)
        {
            var scene = SceneManager.GetSceneByPath(scenePath);
            var loadedForTest = !scene.isLoaded;
            if (loadedForTest)
                scene = EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;

            // The test runner may run while its Game view is unfocused.
            var settings = InputSystem.settings;
            var originalBackgroundBehavior = settings.backgroundBehavior;
            var originalEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            var originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var rig = System.Array.Find(scene.GetRootGameObjects(), root => root.GetComponent<TwoBoneLegIK>()).transform;
                var camera = System.Array.Find(scene.GetRootGameObjects(), root => root.GetComponent<Camera>()).GetComponent<Camera>();
                var hip = rig.Find(planted ? "Body/Hip" : "Hip");
                var knee = hip.Find("Knee");
                var ankle = knee.Find("Ankle");
                var foot = rig.Find("Foot");
                Assert.That(foot, Is.Not.Null, "The bottom cuboid needs its own transform outside the bone chain.");
                var footMesh = foot.GetComponentInChildren<MeshRenderer>();
                Assert.That(footMesh, Is.Not.Null);
                Assert.That(foot.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(1));
                var control = planted ? rig.Find("Body") : foot;
                var controlMesh = planted ? control.Find("Body Mesh").GetComponent<MeshRenderer>() : footMesh;
                var initial = control.position;
                var initialFoot = foot.position;
                var initialKnee = knee.position;
                var target = projectsTarget ? control.Find("Foot Placement Target") : null;
                var initialTarget = target ? target.position : Vector3.zero;
                var measurement = measuresDistance ? control.GetComponent<FootTargetDistance>() : null;
                if (measuresDistance)
                    Assert.That(measurement, Is.Not.Null);
                var initialDistance = measurement ? measurement.Distance : 0f;
                var movement = projectsTarget ? Vector3.left * 1.49f
                    : planted ? new Vector3(-0.35f, -0.3f, 0f) : Vector3.up * 0.27f;
                var upperLength = Vector3.Distance(hip.position, knee.position);
                var lowerLength = Vector3.Distance(knee.position, ankle.position);
                Vector2 start = camera.WorldToScreenPoint(controlMesh.bounds.center);
                Vector2 end = camera.WorldToScreenPoint(controlMesh.bounds.center + movement);
                Physics.SyncTransforms();
                Assert.That(control.GetComponent<BoxCollider>().Raycast(camera.ScreenPointToRay(start), out _, 100f), Is.True,
                    "The drag collider needs to cover the visible control.");

                InputSystem.QueueStateEvent(mouse, new MouseState { position = start });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = start }.WithButton(MouseButton.Left));
                yield return null;
                Assert.That(mouse.leftButton.isPressed, Is.True,
                    $"Clicked state not processed. Focus={Application.isFocused}, enabled={mouse.enabled}, input mode={InputSystem.settings.updateMode}, pos={mouse.position.ReadValue()}");
                Assert.That(Mouse.current, Is.SameAs(mouse), "The synthetic mouse is not current.");
                if (replantsFoot)
                {
                    var smallMovement = Vector3.left * 0.18f;
                    Vector2 nearby = camera.WorldToScreenPoint(controlMesh.bounds.center + smallMovement);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = nearby }.WithButton(MouseButton.Left));
                    yield return null;
                    yield return null;
                    Assert.That(Vector3.Distance(control.position, initial + smallMovement), Is.LessThan(0.001f));
                    Assert.That(Vector3.Distance(foot.position, initialFoot), Is.LessThan(0.001f));
                }

                InputSystem.QueueStateEvent(mouse, new MouseState { position = end }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;

                Assert.That(Vector3.Distance(control.position, initial + movement), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(ankle.position, foot.position), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(hip.position, knee.position), Is.EqualTo(upperLength).Within(0.001f));
                Assert.That(Vector3.Distance(knee.position, ankle.position), Is.EqualTo(lowerLength).Within(0.001f));
                if (planted && !replantsFoot)
                {
                    Assert.That(Vector3.Distance(foot.position, initialFoot), Is.LessThan(0.001f));
                    Assert.That(Vector3.Distance(knee.position, initialKnee), Is.GreaterThan(0.01f));
                }
                if (projectsTarget)
                {
                    Assert.That(target.position.x, Is.EqualTo(initialTarget.x + movement.x).Within(0.001f));
                    Assert.That(target.position.y - initialTarget.y, Is.GreaterThan(0.5f));
                }
                if (measuresDistance)
                {
                    var line = control.GetComponent<LineRenderer>();
                    var sole = foot.Find("Sole Contact");
                    Assert.That(line.enabled, Is.True);
                    Assert.That(Vector3.Distance(line.GetPosition(0), sole.position), Is.LessThan(0.001f));
                    Assert.That(Vector3.Distance(line.GetPosition(1), target.position), Is.LessThan(0.001f));
                    if (replantsFoot)
                    {
                        var ground = System.Array.Find(scene.GetRootGameObjects(), root => root.name == "Ground");
                        var mound = ground.transform.Find("Rounded Mound").GetComponent<Collider>();
                        var down = new Ray(new Vector3(target.position.x, 5f, target.position.z), Vector3.down);
                        Assert.That(mound.Raycast(down, out var hit, 10f), Is.True);
                        Assert.That(Vector3.Distance(sole.position, hit.point), Is.LessThan(0.001f),
                            "Beyond the threshold, the sole should land on the mound under the red marker.");
                        Assert.That(measurement.Distance, Is.LessThan(initialDistance));
                    }
                    else
                    {
                        Assert.That(measurement.Distance, Is.GreaterThan(initialDistance + 0.1f));
                    }
                }

                InputSystem.QueueStateEvent(mouse, new MouseState { position = start });
                yield return null;
                yield return null;
                Assert.That(Vector3.Distance(control.position, initial + movement), Is.LessThan(0.001f));
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                settings.backgroundBehavior = originalBackgroundBehavior;
                settings.editorInputBehaviorInPlayMode = originalEditorInputBehavior;
                Application.runInBackground = originalRunInBackground;
                if (loadedForTest && scene.isLoaded)
                    SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
#endif
