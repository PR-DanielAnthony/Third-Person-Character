using UnityEngine;

[RequireComponent(typeof(CapsuleCollider))]
public class Player : MonoBehaviour
{
    #region Inspector

    [field: Header("References")]
    [field: SerializeField] public PlayerStats PlayerStats { get; private set; }
    [field: SerializeField] public Camera ViewCamera { get; private set; }

    [Header("Steps")]
    [SerializeField] private float stepHeight = 0.4f;

    [Header("Grounding")]
    [SerializeField] private float groundCheckDistance = 0.12f;
    [SerializeField] private float groundStickDistance = 0.35f;

    [Header("Moving Platforms")]
    [SerializeField] private bool inheritPlatformPosition = true;
    [SerializeField] private bool inheritPlatformRotation = true;
    [SerializeField] private bool inheritPlatformYawOnly = true;

    #endregion

    #region Runtime Variables

    // Grounding
    private bool grounded;
    private RaycastHit groundHit;
    private Transform groundTransform;

    // Jumping
    private bool jumping;
    private bool jumpPressed;
    private bool jumpReleased;
    private float coyote;
    private float jumpBuffer;

    // Velocity
    private Vector3 horizontalVel;
    private float verticalVel;

    // Moving platform
    private Vector3 platformLocalPos;
    private Quaternion platformLocalRot;
    private Quaternion platformLastRot;

    #endregion

    #region Components

    private CapsuleCollider capsule;
    private IPlayerInput input;

    #endregion

    #region Constants

    private const float SKIN_WIDTH = 0.015f;
    private const int MAX_SLIDE_ITERATIONS = 5;

    #endregion

    #region Default Functions

    private void Awake()
    {
        capsule = GetComponent<CapsuleCollider>();
        input = GetComponent<IPlayerInput>();

        if (!ViewCamera)
            ViewCamera = Camera.main;
    }

    private void Update()
    {
        HandleJumpTimersAndInput();
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;

        // 1) Carry the player along with the platform we were standing on last frame.
        ApplyPlatformMotion(ref pos, ref rot);

        // 2) Make sure we are not overlapping anything before doing casts.
        Depenetrate(ref pos, rot);

        // 3) Update grounded state (used for acceleration/gravity).
        ProbeGround(pos, rot);

        // 4) Update velocity + facing direction.
        UpdateVelocityAndRotation(dt, ref rot);

        // 5) Try to move with collide-and-slide + stepping.
        Vector3 delta = (horizontalVel + Vector3.up * verticalVel) * dt;
        CollideAndSlide(ref pos, rot, ref delta);
        pos += delta;

        // 6) Stick/snap down to ground (helps with small drops and stable grounding).
        if (verticalVel <= 0f)
        {
            bool zeroVertical = !grounded;
            TrySnapDown(ref pos, rot, groundStickDistance, zeroVertical);
        }

        else if (grounded)
        {
            TrySnapDown(ref pos, rot, groundStickDistance, zeroVertical: false);
        }
        
        transform.SetPositionAndRotation(pos, rot);
        
        // 7) Attach/detach from platforms based on final grounded hit.
        UpdatePlatformAttachment(pos, rot);
    }

    #endregion

    #region Jumping

    private void HandleJumpTimersAndInput()
    {
        jumpPressed = input.Jump;

        if (grounded)
        {
            if (verticalVel == 0f)
                jumping = false;

            coyote = PlayerStats.CoyoteTime;
        }

        else
            coyote -= Time.deltaTime;

        jumpBuffer = jumpPressed
            ? PlayerStats.JumpBufferTime
            : Mathf.Clamp(jumpBuffer - Time.deltaTime, 0f, PlayerStats.JumpBufferTime);

        if (coyote > 0f && jumpBuffer > 0f && !jumping)
            Jump();

        // If player releases jump while rising, increase gravity (short jump).
        if (input.JumpReleased && jumping)
            jumpReleased = true;
    }

    private void Jump()
    {
        jumping = true;
        jumpReleased = false;
        jumpBuffer = 0f;
        grounded = false;
        verticalVel = PlayerStats.JumpForce;
    }

    #endregion

    #region Movement And Rotation

    private void UpdateVelocityAndRotation(float dt, ref Quaternion rot)
    {
        Vector2 moveInput = input?.Movement ?? Vector2.zero;
        Vector3 moveDir = GetCameraRelativeMove(moveInput);

        float accel = grounded ? PlayerStats.GroundAcceleration : PlayerStats.AirAcceleration;
        float decel = grounded ? PlayerStats.GroundDeceleration : PlayerStats.AirDeceleration;
        float rate = moveDir.sqrMagnitude > 0.01f ? accel : decel;

        Vector3 currentHoriz = new Vector3(horizontalVel.x, 0f, horizontalVel.z);
        Vector3 targetHoriz = moveDir * PlayerStats.BaseSpeed;
        currentHoriz = Vector3.MoveTowards(currentHoriz, targetHoriz, rate * dt);

        horizontalVel.x = currentHoriz.x;
        horizontalVel.z = currentHoriz.z;

        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
            rot = Quaternion.Slerp(rot, targetRot, PlayerStats.RotationSpeed * dt);
        }

        if (grounded)
            return;

        float gravity = PlayerStats.FallAcceleration;

        if (jumpReleased && verticalVel > 0f)
            gravity *= PlayerStats.JumpEndEarlyGravityModifier;

        if (Mathf.Abs(verticalVel) < PlayerStats.JumpPeakThreshold)
            gravity /= PlayerStats.JumpPeakTime;

        verticalVel = Mathf.MoveTowards(verticalVel, -PlayerStats.MaxFallSpeed, gravity * dt);
    }

    private Vector3 GetCameraRelativeMove(Vector2 moveInput)
    {
        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();

        Transform camT = ViewCamera ? ViewCamera.transform : null;
        Vector3 fwd = camT ? camT.forward : transform.forward;
        Vector3 right = camT ? camT.right : transform.right;

        fwd.y = 0f;
        right.y = 0f;

        if (fwd.sqrMagnitude > 0.000001)
            fwd.Normalize();

        if (right.sqrMagnitude > 0.000001)
            right.Normalize();

        Vector3 move = fwd * moveInput.y + right * moveInput.x;
        return Vector3.ClampMagnitude(move, 1f);
    }

    #endregion

    #region Collision And Grounding

    private void Depenetrate(ref Vector3 pos, Quaternion rot)
    {
        CapsulePoints cap = GetCapsulePoints(pos, rot);
        Collider[] hits = Physics.OverlapCapsule(cap.p1, cap.p2, cap.radius, PlayerStats.Layers,
            QueryTriggerInteraction.Ignore);

        foreach (var other in hits)
        {
            if (!other || other == capsule)
                continue;

            if (!Physics.ComputePenetration(capsule, pos, rot, other, other.transform.position,
                    other.transform.rotation, out Vector3 dir, out float dist))
                continue;

            if (dist <= 0f)
                continue;

            pos += dir * (dist + SKIN_WIDTH / 2f);
        }
    }

    private void ProbeGround(Vector3 pos, Quaternion rot)
    {
        CapsulePoints cap = GetCapsulePoints(pos, rot);
        float sphereRadius = Mathf.Max(0.01f, cap.radius - SKIN_WIDTH);
        Vector3 origin = cap.p2 + Vector3.up * (SKIN_WIDTH + 0.01f);

        if (Physics.SphereCast(origin, sphereRadius, Vector3.down, out RaycastHit hit, groundCheckDistance + SKIN_WIDTH,
                PlayerStats.Layers, QueryTriggerInteraction.Ignore) && IsWalkable(hit.normal))
        {
            grounded = true;
            groundHit = hit;
        }

        else
            grounded = false;
    }

    private void CollideAndSlide(ref Vector3 pos, Quaternion rot, ref Vector3 remaining)
    {
        Vector3 plane0 = Vector3.zero;
        Vector3 plane1 = Vector3.zero;
        int planeCount = 0;
        bool constrainedBySteepSlope = false;

        for (int iter = 0; iter < MAX_SLIDE_ITERATIONS; iter++)
        {
            float dist = remaining.magnitude;

            if (dist <= 0.0001f)
                break;

            Vector3 dir = remaining / dist;
            CapsulePoints cap = GetCapsulePoints(pos, rot);

            if (!Physics.CapsuleCast(cap.p1, cap.p2, cap.radius, dir, out RaycastHit hit, dist + SKIN_WIDTH,
                    PlayerStats.Layers, QueryTriggerInteraction.Ignore))
                break;

            Vector3 n = hit.normal;
            bool walkable = IsWalkable(n);

            // If already touching/inside, push out to avoid corner pinning.
            if (hit.distance <= 0.00001f)
            {
                if (Physics.ComputePenetration(capsule, pos, rot, hit.collider, hit.collider.transform.position,
                        hit.collider.transform.rotation, out Vector3 sepDir, out float sepDist) && sepDist > 0f)
                {
                    pos += sepDir * (sepDist + SKIN_WIDTH);
                    continue;
                }
            }

            float travel = Mathf.Max(hit.distance - SKIN_WIDTH, 0f);

            if (travel > 0f)
            {
                pos += dir * travel;
                remaining -= dir * travel;
            }

            if (TryStepUp(ref pos, rot, ref remaining))
            {
                grounded = true;
                continue;
            }

            // Ceiling hit.
            if (n.y <= -0.5f && verticalVel > 0f)
                verticalVel = 0f;

            // Landing on walkable ground.
            if (walkable && verticalVel < 0f)
                verticalVel = 0f;

            // Steep slope.
            if (!walkable && n.y > 0.001f)
                constrainedBySteepSlope = true;

            if (planeCount == 0)
            {
                plane0 = n;
                planeCount = 1;
            }

            else if (planeCount == 1 && Vector3.Dot(plane0, n) < 0.98f)
            {
                plane1 = n;
                planeCount = 2;
            }

            if (planeCount == 1)
            {
                float remMag = remaining.magnitude;
                Vector3 projected = Vector3.ProjectOnPlane(remaining, plane0);

                if (walkable)
                {
                    float sq = projected.sqrMagnitude;

                    if (sq > 0.00000001)
                        projected = projected / Mathf.Sqrt(sq) * remMag;
                }

                remaining = projected;
            }

            else
            {
                Vector3 crease = Vector3.Cross(plane0, plane1);
                float sq = crease.sqrMagnitude;

                if (sq < 0.00000001)
                {
                    remaining = Vector3.zero;
                    break;
                }

                crease /= Mathf.Sqrt(sq);
                remaining = Vector3.Project(remaining, crease);
            }

            if (constrainedBySteepSlope && verticalVel <= 0.01f && remaining.y > 0f)
                remaining.y = 0f;

            if (remaining.magnitude <= 0.0001f)
                break;
        }
    }

    private void TrySnapDown(ref Vector3 pos, Quaternion rot, float maxDownDistance, bool zeroVertical)
    {
        CapsulePoints cap = GetCapsulePoints(pos, rot);

        if (!Physics.CapsuleCast(cap.p1, cap.p2, cap.radius, Vector3.down, out RaycastHit hit,
                maxDownDistance + SKIN_WIDTH, PlayerStats.Layers, QueryTriggerInteraction.Ignore))
            return;

        if (!IsWalkable(hit.normal))
            return;

        float travel = Mathf.Max(hit.distance - SKIN_WIDTH, 0f);
        pos += Vector3.down * travel;

        grounded = true;
        groundHit = hit;

        if (zeroVertical)
            verticalVel = 0f;
    }

    private bool TryStepUp(ref Vector3 pos, Quaternion rot, ref Vector3 remaining)
    {
        if (stepHeight <= 0f)
            return false;

        if (!grounded)
            return false;

        if (verticalVel > 0.01f)
            return false;

        Vector3 horiz = new Vector3(remaining.x, 0f, remaining.z);
        float horizDist = horiz.magnitude;

        if (horizDist <= 0.0005f)
            return false;

        Vector3 horizDir = horiz / horizDist;
        Vector3 raisedPos = pos + Vector3.up * stepHeight;

        if (WouldOverlap(raisedPos, rot))
            return false;

        CapsulePoints raisedCap = GetCapsulePoints(raisedPos, rot);

        if (Physics.CapsuleCast(raisedCap.p1, raisedCap.p2, raisedCap.radius, horizDir, out _,
                horizDist + SKIN_WIDTH, PlayerStats.Layers, QueryTriggerInteraction.Ignore))
            return false;

        Vector3 forwardPos = raisedPos + horizDir * horizDist;
        CapsulePoints forwardCap = GetCapsulePoints(forwardPos, rot);
        float downDist = stepHeight + groundStickDistance + SKIN_WIDTH;

        if (!Physics.CapsuleCast(forwardCap.p1, forwardCap.p2, forwardCap.radius, Vector3.down, out RaycastHit downHit,
                downDist, PlayerStats.Layers, QueryTriggerInteraction.Ignore))
            return false;

        if (!IsWalkable(downHit.normal))
            return false;

        float drop = Mathf.Max(downHit.distance - SKIN_WIDTH, 0f);

        pos = forwardPos + Vector3.down * drop;
        remaining -= horizDir * horizDist;

        if (verticalVel < 0f)
            verticalVel = 0f;

        return true;
    }

    private bool WouldOverlap(Vector3 testPos, Quaternion rot)
    {
        CapsulePoints cap = GetCapsulePoints(testPos, rot);
        Collider[] hits = Physics.OverlapCapsule(cap.p1, cap.p2, cap.radius, PlayerStats.Layers,
            QueryTriggerInteraction.Ignore);

        foreach (var other in hits)
        {
            if (other && other != capsule)
                return true;
        }

        return false;
    }

    private bool IsWalkable(Vector3 normal)
    {
        float minY = Mathf.Cos(PlayerStats.MaxSlopeAngle * Mathf.Deg2Rad);
        return normal.y >= minY;
    }

    #endregion

    #region Moving Platforms

    private void ApplyPlatformMotion(ref Vector3 pos, ref Quaternion rot)
    {
        if (!groundTransform)
            return;

        if (inheritPlatformPosition)
            pos = groundTransform.TransformPoint(platformLocalPos);

        if (inheritPlatformRotation)
        {
            if (inheritPlatformYawOnly)
            {
                float yawDelta = ComputeYawDeltaDegrees(platformLastRot, groundTransform.rotation);

                if (Mathf.Abs(yawDelta) > 0.0001f)
                    rot = Quaternion.AngleAxis(yawDelta, Vector3.up) * rot;
            }

            // Full rotation inheritance
            else
                rot = groundTransform.rotation * platformLocalRot;
        }

        platformLastRot = groundTransform.rotation;
    }

    private void UpdatePlatformAttachment(Vector3 pos, Quaternion rot)
    {
        if (!grounded || !groundHit.collider)
        {
            groundTransform = null;
            return;
        }

        groundTransform = groundHit.collider.transform;
        platformLocalPos = groundTransform.InverseTransformPoint(pos);
        platformLocalRot = Quaternion.Inverse(groundTransform.rotation) * rot;
        platformLastRot = groundTransform.rotation;
    }

    private static float ComputeYawDeltaDegrees(Quaternion from, Quaternion to)
    {
        Vector3 f0 = from * Vector3.forward;
        Vector3 f1 = to * Vector3.forward;

        f0.y = 0f;
        f1.y = 0f;

        if (f0.sqrMagnitude < 1e-8f || f1.sqrMagnitude < 1e-8f)
            return 0f;

        f0.Normalize();
        f1.Normalize();
        return Vector3.SignedAngle(f0, f1, Vector3.up);
    }

    #endregion

    #region Capsule Helpers

    private CapsulePoints GetCapsulePoints(Vector3 position, Quaternion rotation)
    {
        Vector3 scale = transform.lossyScale;
        float baseRadius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float radius = Mathf.Max(0.01f, baseRadius);
        float height = Mathf.Max(capsule.height * Mathf.Abs(scale.y), 2f * radius);

        Vector3 center = position + rotation * Vector3.Scale(capsule.center, scale);
        Vector3 up = rotation * Vector3.up;

        float half = height / 2f - radius;
        Vector3 p1 = center + up * half;
        Vector3 p2 = center - up * half;

        return new CapsulePoints(p1, p2, radius);
    }

    private readonly struct CapsulePoints
    {
        public readonly Vector3 p1;
        public readonly Vector3 p2;
        public readonly float radius;

        public CapsulePoints(Vector3 p1, Vector3 p2, float radius)
        {
            this.p1 = p1;
            this.p2 = p2;
            this.radius = radius;
        }
    }

    #endregion
}