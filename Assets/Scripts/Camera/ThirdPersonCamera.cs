using UnityEngine;
using UnityEngine.InputSystem;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Rotation")]
    [SerializeField] private float sensitivity = 40f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 70f;

    [Header("Zoom")]
    [SerializeField] private float distance = 6f;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 12f;
    [SerializeField] private float zoomSpeed = 2f;

    [Header("Collision")]
    [SerializeField] private float collisionRadius = 0.3f;
    [SerializeField] private LayerMask collisionLayers = ~0;

    [Header("Reset")]
    [SerializeField] private Key resetKey = Key.R;

    private float yaw;
    private float pitch = 15f;
    private float defaultYaw;
    private float defaultDistance;
    private float defaultPitch;
    private float desiredDistance;

    private void Start()
    {
        desiredDistance = distance;
        defaultYaw = yaw;
        defaultPitch = pitch;
        defaultDistance = distance;
    }

    private void LateUpdate()
    {
        if (!target)
            return;

        if (Mouse.current.rightButton.isPressed)
        {
            yaw += Mouse.current.delta.x.ReadValue() * (sensitivity * Time.deltaTime);
            pitch -= Mouse.current.delta.y.ReadValue() * (sensitivity * Time.deltaTime);
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        float scroll = Mouse.current.scroll.ReadValue().y;

        if (Mathf.Abs(scroll) > 0.01f)
        {
            desiredDistance -= scroll * zoomSpeed * Time.deltaTime;
            desiredDistance = Mathf.Clamp(desiredDistance, minDistance, maxDistance);
        }

        if (Keyboard.current[resetKey].wasPressedThisFrame)
        {
            yaw = target.eulerAngles.y;
            pitch = defaultPitch;
            desiredDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
        }

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 desiredOffset = rot * (Vector3.back * desiredDistance);
        Vector3 desiredPosition = target.position + desiredOffset;

        Vector3 targetPos = target.position;
        Vector3 direction = desiredPosition - targetPos;
        float desiredLength = direction.magnitude;

        if (Physics.SphereCast(targetPos, collisionRadius, direction.normalized, out RaycastHit hit, desiredLength,
                collisionLayers))
            distance = hit.distance - 0.05f;

        else
            distance = desiredDistance;

        Vector3 finalPosition = targetPos + rot * (Vector3.back * distance);
        transform.position = finalPosition;
        transform.rotation = rot;
    }
}