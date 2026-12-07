using UnityEngine;

namespace ProceduralAnimation
{
    [ExecuteAlways]
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(LineRenderer))]
    [DisallowMultipleComponent]
    public sealed class FootTargetDistance : MonoBehaviour
    {
        [SerializeField] private Transform soleContact;
        [SerializeField] private Transform placementTarget;

        private LineRenderer line;

        private bool HasEndpoints => soleContact && placementTarget;
        internal Transform SoleContact => soleContact;
        public float Distance => HasEndpoints ? Vector3.Distance(soleContact.position, placementTarget.position) : 0f;

        private void OnEnable()
        {
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update += PreviewInEditor;
#endif
            UpdateLine();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= PreviewInEditor;
#endif
            if (line)
                line.enabled = false;
        }

#if UNITY_EDITOR
        private void PreviewInEditor()
        {
            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                UpdateLine();
        }

        private void OnDrawGizmos()
        {
            if (!isActiveAndEnabled || !HasEndpoints || Camera.current?.cameraType != CameraType.SceneView)
                return;

            var midpoint = (soleContact.position + placementTarget.position) * 0.5f;
            UnityEditor.Handles.Label(midpoint + Vector3.up * 0.13f, $"{Distance:0.00} u", UnityEditor.EditorStyles.helpBox);
        }
#endif

        private void LateUpdate()
        {
            if (Application.IsPlaying(gameObject))
                UpdateLine();
        }

        internal void UpdateLine()
        {
            if (!line)
                return;

            line.enabled = HasEndpoints;
            if (!line.enabled)
                return;

            line.SetPosition(0, soleContact.position);
            line.SetPosition(1, placementTarget.position);
        }

        private void OnGUI()
        {
            if (Application.IsPlaying(gameObject) && HasEndpoints && Event.current.type == EventType.Repaint)
                GUI.Box(new Rect(16f, 16f, 152f, 26f), $"Foot to target   {Distance:0.00} u");
        }
    }
}
