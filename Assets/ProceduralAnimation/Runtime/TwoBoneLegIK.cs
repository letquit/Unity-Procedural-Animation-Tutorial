using UnityEngine;

namespace ProceduralAnimation
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class TwoBoneLegIK : MonoBehaviour
    {
        private const float DirectionEpsilon = 0.000001f;

        [SerializeField] private Transform hip;
        [SerializeField] private Transform knee;
        [SerializeField] private Transform ankle;
        [SerializeField] private Transform footTarget;
        [SerializeField] private Transform kneeHint;
        [SerializeField, Tooltip("Optional body to keep within reach of a planted foot.")]
        private Transform body;
        [SerializeField, Tooltip("Disable when another component calls Solve after placing the foot.")]
        private bool autoSolve = true;

        internal Transform FootTarget => footTarget;
        internal Transform Ankle => ankle;
        internal Vector3 HipPosition => hip.position;

        internal bool CanReach(Vector3 target, Vector3 hipOffset)
        {
            return CanReachFrom(target, hip.position + hipOffset);
        }

        internal bool CanReachFrom(Vector3 target, Vector3 hipPosition)
        {
            var upperLength = Vector3.Distance(hip.position, knee.position);
            var lowerLength = Vector3.Distance(knee.position, ankle.position);
            var distance = Vector3.Distance(hipPosition, target);
            return distance >= Mathf.Abs(upperLength - lowerLength) && distance <= upperLength + lowerLength;
        }

        private void OnEnable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update += PreviewInEditor;
#endif
            if (autoSolve)
                Solve();
        }

#if UNITY_EDITOR
        private (Vector3 Hip, Vector3 Foot, Quaternion FootRotation, Vector3 Hint)? previewPose;

        private void OnDisable()
        {
            UnityEditor.EditorApplication.update -= PreviewInEditor;
            previewPose = null;
        }

        private void PreviewInEditor()
        {
            if (!autoSolve || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || !hip || !footTarget || !kneeHint)
                return;

            var pose = (hip.position, footTarget.position, footTarget.rotation, kneeHint.position);
            if (previewPose.HasValue && previewPose.Value.Equals(pose))
                return;

            previewPose = pose;
            Solve();
        }
#endif

        private void LateUpdate()
        {
            if (autoSolve && Application.IsPlaying(gameObject))
                Solve();
        }

        public void Solve()
        {
            if (!hip || !knee || !ankle || !footTarget || !kneeHint)
                return;

            var root = hip.position;
            var upperLength = Vector3.Distance(root, knee.position);
            var lowerLength = Vector3.Distance(knee.position, ankle.position);
            var target = footTarget.position;
            if (body && upperLength > DirectionEpsilon && lowerLength > DirectionEpsilon)
            {
                // Give the planted endpoint priority by limiting the hip instead of the ankle.
                var offset = root - target;
                offset.y = Mathf.Max(0f, offset.y);
                var distance = offset.magnitude;
                var minReach = Mathf.Abs(upperLength - lowerLength);
                var maxReach = upperLength + lowerLength;
                var direction = distance > DirectionEpsilon ? offset / distance : Vector3.up;
                var clampedRoot = target + direction * Mathf.Clamp(distance, minReach, maxReach);
                if (distance < minReach || distance > maxReach || root.y < target.y)
                {
                    body.position += clampedRoot - root;
                    root = hip.position;
                }
            }

            if (!TrySolve(root, target, kneeHint.position, upperLength, lowerLength,
                    out var kneePosition, out var anklePosition, out var planeNormal))
                return;

            // Both authored child offsets point along local +Y. Rotate the bones without stretching them.
            hip.rotation = Quaternion.LookRotation(planeNormal, kneePosition - root);
            knee.rotation = Quaternion.LookRotation(planeNormal, anklePosition - kneePosition);
            ankle.rotation = footTarget.rotation;
        }

        public static bool TrySolve(Vector3 hip, Vector3 target, Vector3 hint, float upperLength,
            float lowerLength, out Vector3 knee, out Vector3 ankle, out Vector3 planeNormal)
        {
            knee = ankle = hip;
            planeNormal = Vector3.zero;
            if (upperLength <= DirectionEpsilon || lowerLength <= DirectionEpsilon)
                return false;

            var delta = target - hip;
            var distance = delta.magnitude;
            var aim = distance > DirectionEpsilon ? delta / distance : Vector3.down;
            var towardHint = Vector3.ProjectOnPlane(hint - hip, aim);
            if (towardHint.sqrMagnitude <= DirectionEpsilon * DirectionEpsilon)
            {
                var fallback = Mathf.Abs(aim.y) < 0.9f ? Vector3.up : Vector3.forward;
                towardHint = Vector3.ProjectOnPlane(fallback, aim);
            }

            var bend = towardHint / towardHint.magnitude;
            planeNormal = Vector3.Cross(aim, bend);
            var minReach = Mathf.Abs(upperLength - lowerLength);
            var maxReach = upperLength + lowerLength;
            var reach = Mathf.Clamp(distance, minReach, maxReach);
            ankle = hip + aim * reach;

            if (reach >= maxReach)
            {
                knee = hip + aim * upperLength;
            }
            else if (minReach > 0f && reach <= minReach)
            {
                knee = hip + aim * (upperLength > lowerLength ? upperLength : -upperLength);
            }
            else
            {
                // The law of cosines gives the knee's projection on the hip-to-target axis.
                var along = reach > 0f
                    ? (reach * reach + (upperLength - lowerLength) * maxReach) / (2f * reach)
                    : 0f;
                var height = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                knee = hip + aim * along + bend * height;
            }

            return true;
        }

        private void OnDrawGizmosSelected()
        {
            if (!knee || !kneeHint)
                return;

            Gizmos.color = new Color(1f, 0.7f, 0.15f);
            Gizmos.DrawWireSphere(kneeHint.position, 0.07f);
            Gizmos.DrawLine(knee.position, kneeHint.position);
        }
    }
}
