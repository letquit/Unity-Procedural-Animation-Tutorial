#if UNITY_EDITOR
using System;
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
    public class ZigzagBodyDragTests
    {
        [UnityTest]
        public IEnumerator DraggingTheBodyMovesItAcrossTheGroundAndReplantsAllFourFeet()
        {
            const string path = "Assets/Scenes/Step07_ZigzagLegs.unity";
            var scene = SceneManager.GetSceneByPath(path);
            var loadedForTest = !scene.isLoaded;
            if (loadedForTest)
                scene = EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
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
                var body = roots.SelectMany(root => root.GetComponentsInChildren<DemoTargetDrag>()).Single().transform;
                var camera = Array.Find(roots, root => root.GetComponent<Camera>()).GetComponent<Camera>();
                var bodyStart = body.position;
                var meshCenter = body.Find("Body Mesh").GetComponent<Renderer>().bounds.center;
                var delta = new Vector3(0.9f, 0f, 0.4f);
                var feet = body.parent.Find("Planted Feet");
                var initialFootPositions = feet.Cast<Transform>().ToDictionary(foot => foot.name, foot => foot.position);
                Vector2 start = camera.WorldToScreenPoint(meshCenter);
                Vector2 end = camera.WorldToScreenPoint(meshCenter + delta);

                InputSystem.QueueStateEvent(mouse, new MouseState { position = start });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = start }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = end }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;

                Assert.That(Vector3.Distance(body.position, bodyStart + delta), Is.LessThan(0.002f));
                var legs = body.GetComponentsInChildren<TwoBoneLegIK>();
                Assert.That(legs.Length, Is.EqualTo(4));
                foreach (var leg in legs)
                {
                    var ankle = leg.transform.Find("Hip/Knee/Ankle");
                    var foot = feet.Find(leg.name);
                    Assert.That(Vector3.Distance(foot.position, initialFootPositions[leg.name] + delta), Is.LessThan(0.002f));
                    Assert.That(Vector3.Distance(ankle.position, foot.position), Is.LessThan(0.002f));
                }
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
    }
}
#endif
