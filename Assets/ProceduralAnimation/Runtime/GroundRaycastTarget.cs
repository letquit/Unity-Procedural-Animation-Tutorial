using System;
using UnityEngine;

namespace ProceduralAnimation
{
    [ExecuteAlways]
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class GroundRaycastTarget : MonoBehaviour
    {
        [SerializeField] private Transform placementTarget;
        [SerializeField] private Collider ground;
        [SerializeField] private Collider mound;
        [SerializeField, Min(0f)] private float targetClearance = 0.1f;
        [SerializeField, Min(0f)] private float rayStartAboveBody = 0.5f;
        [SerializeField, Min(0.01f)] private float rayDistance = 8f;

        private Vector3 rayOrigin;
        private Vector3? surfacePoint;
        internal event Action<Vector3?> Projected;

#if UNITY_EDITOR
        private void OnEnable() => UnityEditor.EditorApplication.update += PreviewInEditor;

        private void OnDisable() => UnityEditor.EditorApplication.update -= PreviewInEditor;

        private void PreviewInEditor()
        {
            if (!this || !isActiveAndEnabled || !placementTarget || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Physics.SyncTransforms();
            UpdateProjection();
        }
#endif

        private void LateUpdate()
        {
            if (Application.IsPlaying(gameObject))
                UpdateProjection();
        }

        internal Vector3? UpdateProjection()
        {
            ProjectTarget();
            Projected?.Invoke(surfacePoint);
            return surfacePoint;
        }

        private void ProjectTarget()
        {
            if (!placementTarget)
            {
                surfacePoint = null;
                return;
            }

            var position = placementTarget.position;
            // Keep the ray above the surface even while the marker is below the mound.
            rayOrigin = new Vector3(position.x, transform.position.y + rayStartAboveBody, position.z);
            surfacePoint = CastDown(rayOrigin, rayDistance);
            if (!surfacePoint.HasValue)
                return;

            var height = surfacePoint.Value.y + targetClearance;
            if (Mathf.Abs(position.y - height) > 0.0001f)
                placementTarget.position = new Vector3(position.x, height, position.z);
        }

        internal Vector3? CastDown(Vector3 origin, float distance)
        {
            var ray = new Ray(origin, Vector3.down);
            var hasGround = TryHit(ground, ray, distance, out var groundHit);
            if (TryHit(mound, ray, hasGround ? groundHit.distance : distance, out var moundHit))
                return moundHit.point;

            return hasGround ? groundHit.point : null;
        }

        private static bool TryHit(Collider surface, Ray ray, float distance, out RaycastHit hit)
        {
            hit = default;
            return surface && surface.enabled && surface.gameObject.activeInHierarchy
                && surface.Raycast(ray, out hit, distance);
        }

        private void OnDrawGizmosSelected()
        {
            if (!isActiveAndEnabled || !placementTarget || !surfacePoint.HasValue)
                return;

            Gizmos.color = new Color(0.1f, 0.66f, 0.9f, 0.8f);
            Gizmos.DrawLine(rayOrigin, surfacePoint.Value);
            Gizmos.DrawWireSphere(surfacePoint.Value, 0.045f);
        }
    }
}
