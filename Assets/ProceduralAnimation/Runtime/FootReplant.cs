using UnityEngine;

namespace ProceduralAnimation
{
    [ExecuteAlways]
    [RequireComponent(typeof(GroundRaycastTarget), typeof(FootTargetDistance))]
    [DisallowMultipleComponent]
    public sealed class FootReplant : MonoBehaviour
    {
        [SerializeField] private Transform foot;
        [SerializeField] private TwoBoneLegIK legIK;
        [SerializeField, Min(0f), Tooltip("Maximum distance from the planted sole to the red target before the foot replants.")]
        private float replantDistance = 0.75f;

        private GroundRaycastTarget projection;
        private FootTargetDistance measurement;

        private void OnEnable()
        {
            projection = GetComponent<GroundRaycastTarget>();
            measurement = GetComponent<FootTargetDistance>();
            projection.Projected += UpdateLeg;
        }

        private void OnDisable()
        {
            if (projection)
                projection.Projected -= UpdateLeg;
        }

        private void UpdateLeg(Vector3? surfacePoint)
        {
            if (!this || !isActiveAndEnabled || !foot || !legIK || !measurement)
                return;

            // Both previews use the same order: project, move the sole if needed, then solve the leg.
            var sole = measurement.SoleContact;
            if (surfacePoint.HasValue && sole && measurement.Distance > replantDistance)
            {
                var offset = surfacePoint.Value - sole.position;
                if (offset.sqrMagnitude > 0.00000001f)
                    foot.position += offset;
            }

            legIK.Solve();
            if (measurement.isActiveAndEnabled)
                measurement.UpdateLine();
        }
    }
}
