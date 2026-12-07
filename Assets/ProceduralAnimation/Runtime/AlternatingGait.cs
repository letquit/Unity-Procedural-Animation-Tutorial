using UnityEngine;

namespace ProceduralAnimation
{
    [ExecuteAlways]
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    public sealed class AlternatingGait : MonoBehaviour
    {
        private const float ContactTolerance = 0.012f;
        private const int SwingReachSamples = 16;

        [Header("Diagonal pairs")]
        [SerializeField] private TwoBoneLegIK pairAFirst;
        [SerializeField] private TwoBoneLegIK pairASecond;
        [SerializeField] private TwoBoneLegIK pairBFirst;
        [SerializeField] private TwoBoneLegIK pairBSecond;
        [Header("Step")]
        [SerializeField, Min(0.01f)] private float stepDistance = 0.75f;
        [SerializeField, Min(0.05f)] private float stepDuration = 0.34f;
        [SerializeField, Min(0.01f)] private float stepHeight = 0.28f;
        [Header("Body center")]
        [SerializeField] private bool followFeet;
        [SerializeField, Tooltip("World-space offset from the mean position of all four soles.")]
        private Vector3 bodyOffset = Vector3.up * 2f;
        [SerializeField, Min(0.01f), Tooltip("Maximum horizontal stride when the body follows the feet.")]
        private float maxStride = 1.1f;
        [Header("Body tilt")]
        [SerializeField, Tooltip("Roll the body around its forward axis to match the height difference between the left and right feet.")]
        private bool tiltWithFeet;
        [SerializeField, Range(0f, 45f)] private float maxRoll = 30f;

        private Leg[] legs;
        private int activePair = -1;
        private int nextPair;
        private float elapsed;
        private float swingHeight;
        private Vector3 lastBodyPosition;
#if UNITY_EDITOR
        private double lastEditorTime;
#endif

        private void OnEnable()
        {
            activePair = -1;
            nextPair = 0;
            lastBodyPosition = transform.position;
            if (!pairAFirst || !pairASecond || !pairBFirst || !pairBSecond)
                return;

            legs = new[] { new Leg(pairAFirst, transform), new Leg(pairASecond, transform),
                new Leg(pairBFirst, transform), new Leg(pairBSecond, transform) };
#if UNITY_EDITOR
            lastEditorTime = UnityEditor.EditorApplication.timeSinceStartup;
            UnityEditor.EditorApplication.update += PreviewInEditor;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += SettleBeforeSaving;
#endif
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= PreviewInEditor;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= SettleBeforeSaving;
#endif
            if (activePair >= 0)
                FinishStep(false);
            legs = null;
        }

        private void LateUpdate()
        {
            if (Application.IsPlaying(gameObject))
                Tick(Mathf.Min(Time.deltaTime, 0.05f));
        }

#if UNITY_EDITOR
        private void PreviewInEditor()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var now = UnityEditor.EditorApplication.timeSinceStartup;
            var deltaTime = Mathf.Min((float)(now - lastEditorTime), 0.05f);
            lastEditorTime = now;
            Physics.SyncTransforms();
            var wasStepping = activePair >= 0;
            Tick(deltaTime);
            if (wasStepping || activePair >= 0)
                UnityEditor.SceneView.RepaintAll();
        }

        private void SettleBeforeSaving(UnityEngine.SceneManagement.Scene scene, string path)
        {
            // Keep scene files in a planted pose, including AutoSave before entering Play Mode.
            if (scene == gameObject.scene && activePair >= 0)
            {
                FinishStep(IsSupported(activePair) && (!followFeet || GetReachableSwing(activePair, 1f, out _, out _)));
                if (followFeet)
                    UpdateBodyFromFeet();
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!followFeet || legs == null)
                return;

            var pose = CalculateBodyPose();
            var center = pose.position - bodyOffset;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(center, 0.08f);
            Gizmos.DrawLine(center, pose.position);
        }
#endif

        private void Tick(float deltaTime)
        {
            if (legs == null)
                return;

            if (!followFeet)
                KeepBodyWithinReach();
            foreach (var leg in legs)
            {
                leg.SurfacePoint = leg.Projection.UpdateProjection();
                if (!followFeet)
                    leg.IK.Solve();
            }

            AdvanceFeet(deltaTime);
            if (followFeet)
                UpdateBodyFromFeet();
        }

        private Pose CalculateBodyPose(int moving = -2, Vector3 first = default, Vector3 second = default)
        {
            var sum = Vector3.zero;
            var left = Vector3.zero;
            var right = Vector3.zero;
            var leftCount = 0;
            var rightCount = 0;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                var sole = i == moving ? first : i == moving + 1 ? second : leg.Distance.SoleContact.position;
                sum += sole;
                if (leg.IsLeft)
                {
                    left += sole;
                    leftCount++;
                }
                else
                {
                    right += sole;
                    rightCount++;
                }
            }

            var position = sum / legs.Length + bodyOffset;
            var rotation = transform.rotation;
            var heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (tiltWithFeet && leftCount > 0 && rightCount > 0 && heading.sqrMagnitude > 0.0001f)
            {
                var level = Quaternion.LookRotation(heading, Vector3.up);
                var crossSlope = right / rightCount - left / leftCount;
                var width = Mathf.Max(0.001f, Vector3.Dot(crossSlope, level * Vector3.right));
                var roll = Mathf.Atan2(crossSlope.y, width) * Mathf.Rad2Deg;
                rotation = level * Quaternion.AngleAxis(Mathf.Clamp(roll, -maxRoll, maxRoll), Vector3.forward);
            }

            return new Pose(position, rotation);
        }

        private void UpdateBodyFromFeet()
        {
            var pose = CalculateBodyPose();
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            foreach (var leg in legs)
                leg.IK.Solve();
        }

        private void AdvanceFeet(float deltaTime)
        {
            if (activePair < 0 && !TryBeginStep(nextPair))
                TryBeginStep(1 - nextPair);

            if (activePair < 0 || !IsSupported(activePair))
                return;

            elapsed += deltaTime;
            var progress = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, stepDuration));
            if (followFeet)
            {
                if (!GetReachableSwing(activePair, progress, out var first, out var second))
                {
                    FinishStep(false);
                    return;
                }

                if (progress >= 1f)
                    FinishStep(true);
                else
                {
                    if (legs[activePair * 2].Landing.HasValue)
                        legs[activePair * 2].PlaceSole(first, solveImmediately: false);
                    if (legs[activePair * 2 + 1].Landing.HasValue)
                        legs[activePair * 2 + 1].PlaceSole(second, solveImmediately: false);
                }
                return;
            }

            if (progress >= 1f)
            {
                FinishStep(true);
                return;
            }

            // Both legs in the active pair share one swing curve and one clock.
            for (var i = activePair * 2; i < activePair * 2 + 2; i++)
            {
                var leg = legs[i];
                if (leg.Landing.HasValue)
                    leg.PlaceSole(GetSwingSole(leg, progress), solveImmediately: true);
            }
        }

        private bool TryBeginStep(int pair)
        {
            if (!IsSupported(pair))
                return false;

            var first = legs[pair * 2];
            var second = legs[pair * 2 + 1];
            first.Start = first.Distance.SoleContact.position;
            second.Start = second.Distance.SoleContact.position;
            var firstTarget = first.Distance.Distance > stepDistance ? first.SurfacePoint : null;
            var secondTarget = second.Distance.Distance > stepDistance ? second.SurfacePoint : null;
            if (!firstTarget.HasValue && !secondTarget.HasValue)
                return false;

            // Swinging feet also move the body center. Shorten the stride and lift if
            // the resulting body motion would exceed any leg's reach during the step.
            for (var scale = 1f; scale >= 0.125f; scale *= 0.5f)
            {
                swingHeight = stepHeight * scale;
                first.Landing = followFeet ? LimitStride(first, firstTarget, scale) : firstTarget;
                second.Landing = followFeet ? LimitStride(second, secondTarget, scale) : secondTarget;
                if ((first.Landing.HasValue || second.Landing.HasValue) && (!followFeet || CanSwing(pair)))
                {
                    activePair = pair;
                    elapsed = 0f;
                    return true;
                }
            }

            first.Landing = second.Landing = null;
            return false;
        }

        private Vector3? LimitStride(Leg leg, Vector3? landing, float scale)
        {
            if (!landing.HasValue)
                return null;

            var horizontal = Vector3.ProjectOnPlane(landing.Value - leg.Start, Vector3.up);
            if (scale == 1f && horizontal.sqrMagnitude <= maxStride * maxStride)
                return landing;

            // Reproject the shorter stride so it still ends on the terrain.
            var point = leg.Start + Vector3.ClampMagnitude(horizontal, maxStride) * scale;
            return leg.Projection.CastDown(new Vector3(point.x, transform.position.y + 0.5f, point.z), 8f);
        }

        private Vector3 GetSwingSole(Leg leg, float progress)
        {
            if (!leg.Landing.HasValue)
                return leg.Distance.SoleContact.position;
            if (progress >= 1f)
                return leg.Landing.Value;

            var sole = Vector3.Lerp(leg.Start, leg.Landing.Value, Mathf.SmoothStep(0f, 1f, progress));
            var surface = leg.Projection.CastDown(new Vector3(sole.x, transform.position.y + 0.5f, sole.z), 8f);
            if (surface.HasValue)
                sole.y = Mathf.Max(sole.y, surface.Value.y);
            return sole + Vector3.up * (4f * progress * (1f - progress) * swingHeight);
        }

        private bool CanSwing(int pair)
        {
            for (var sample = 1; sample <= SwingReachSamples; sample++)
            {
                if (!GetReachableSwing(pair, sample / (float)SwingReachSamples, out _, out _))
                    return false;
            }

            return true;
        }

        private bool GetReachableSwing(int pair, float progress, out Vector3 first, out Vector3 second)
        {
            var moving = pair * 2;
            first = GetSwingSole(legs[moving], progress);
            second = GetSwingSole(legs[moving + 1], progress);
            var pose = CalculateBodyPose(moving, first, second);
            var rotationDelta = pose.rotation * Quaternion.Inverse(transform.rotation);
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                var currentSole = leg.Distance.SoleContact.position;
                var nextSole = i == moving ? first : i == moving + 1 ? second : currentSole;
                var nextTarget = leg.IK.FootTarget.position + (nextSole - currentSole);
                var nextHip = pose.position + rotationDelta * (leg.IK.HipPosition - transform.position);
                if (!leg.IK.CanReachFrom(nextTarget, nextHip))
                    return false;
            }

            return true;
        }

        private bool IsSupported(int pair)
        {
            var support = (1 - pair) * 2;
            return legs[support].IsGrounded() && legs[support + 1].IsGrounded();
        }

        private void FinishStep(bool land)
        {
            for (var i = activePair * 2; i < activePair * 2 + 2; i++)
            {
                var leg = legs[i];
                if (leg.Landing.HasValue && leg.IK && leg.Distance && leg.Distance.SoleContact)
                    leg.PlaceSole(land ? leg.Landing.Value : leg.Start, solveImmediately: !followFeet);
                leg.Landing = null;
            }

            nextPair = 1 - activePair;
            activePair = -1;
        }

        private void KeepBodyWithinReach()
        {
            var requested = transform.position;
            if (requested != lastBodyPosition && !AllFeetReachable(Vector3.zero)
                && AllFeetReachable(lastBodyPosition - requested))
            {
                // A large drag should reach the edge of the stance without pulling a foot off the ground.
                var reachable = 0f;
                var unreachable = 1f;
                for (var i = 0; i < 16; i++)
                {
                    var middle = (reachable + unreachable) * 0.5f;
                    var position = Vector3.Lerp(lastBodyPosition, requested, middle);
                    if (AllFeetReachable(position - requested))
                        reachable = middle;
                    else
                        unreachable = middle;
                }

                transform.position = Vector3.Lerp(lastBodyPosition, requested, reachable);
            }

            lastBodyPosition = transform.position;
        }

        private bool AllFeetReachable(Vector3 bodyOffset)
        {
            foreach (var leg in legs)
            {
                var target = leg.IK.FootTarget.position;
                if (!leg.IK.CanReach(target, bodyOffset))
                    return false;
                if (leg.Landing.HasValue && !leg.IK.CanReach(target + leg.Landing.Value - leg.Distance.SoleContact.position, bodyOffset))
                    return false;
            }

            return true;
        }

        private sealed class Leg
        {
            internal readonly TwoBoneLegIK IK;
            internal readonly GroundRaycastTarget Projection;
            internal readonly FootTargetDistance Distance;
            internal readonly bool IsLeft;
            internal Vector3? SurfacePoint;
            internal Vector3? Landing;
            internal Vector3 Start;

            internal Leg(TwoBoneLegIK ik, Transform body)
            {
                IK = ik;
                Projection = ik.GetComponent<GroundRaycastTarget>();
                Distance = ik.GetComponent<FootTargetDistance>();
                IsLeft = body.InverseTransformPoint(ik.HipPosition).x < 0f;
            }

            internal bool IsGrounded()
            {
                var sole = Distance.SoleContact.position;
                var hit = Projection.CastDown(sole + Vector3.up * ContactTolerance, 2f * ContactTolerance);
                return hit.HasValue && (IK.Ankle.position - IK.FootTarget.position).sqrMagnitude < ContactTolerance * ContactTolerance;
            }

            internal void PlaceSole(Vector3 point, bool solveImmediately)
            {
                IK.FootTarget.position += point - Distance.SoleContact.position;
                if (solveImmediately)
                    IK.Solve();
                if (Distance.isActiveAndEnabled)
                    Distance.UpdateLine();
            }
        }
    }
}
