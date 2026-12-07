using UnityEngine;
using UnityEngine.InputSystem;

namespace ProceduralAnimation
{
    [SelectionBase]
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class DemoTargetDrag : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField, Tooltip("Move across the world XZ plane while keeping the same height.")]
        private bool dragOnGroundPlane;
        [SerializeField, Tooltip("Optional Transform to move while dragging this object's hitbox.")]
        private Transform moveTarget;

        private BoxCollider hitbox;
        private Plane dragPlane;
        private Vector3 grabOffset;
        private bool dragging;

        private void Awake() => hitbox = GetComponent<BoxCollider>();

        private void OnDisable() => dragging = false;

        private void Update()
        {
            var mouse = Mouse.current;
            if (!viewCamera || mouse == null || !mouse.leftButton.isPressed)
            {
                dragging = false;
                return;
            }

            var ray = viewCamera.ScreenPointToRay(mouse.position.ReadValue());
            var movable = moveTarget ? moveTarget : transform;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                var planeNormal = dragOnGroundPlane ? Vector3.up
                    : (transform.parent ? transform.parent.forward : Vector3.forward);
                dragPlane = new Plane(planeNormal, transform.position);
                dragging = false;
                if (hitbox.Raycast(ray, out _, viewCamera.farClipPlane)
                    && dragPlane.Raycast(ray, out var distance))
                {
                    dragging = true;
                    grabOffset = movable.position - ray.GetPoint(distance);
                }
            }

            if (dragging && dragPlane.Raycast(ray, out var dragDistance))
                movable.position = ray.GetPoint(dragDistance) + grabOffset;
        }
    }
}
