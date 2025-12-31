using UnityEngine;

[CreateAssetMenu(fileName = "Player Stats", menuName = "Scriptable Objects/Player Stats")]
public class PlayerStats : ScriptableObject
{
    [field: Header("Ground Movement")]
    [field: SerializeField] public float BaseSpeed { get; private set; }
    [field: SerializeField] public float GroundAcceleration { get; private set; }
    [field: SerializeField] public float GroundDeceleration { get; private set; }
    [field: SerializeField] public float GroundCheckDistance { get; private set; }
    [field: SerializeField] public float MaxSlopeAngle { get; private set; }
    [field: SerializeField] public float RotationSpeed { get; private set; }
    [field: SerializeField] public LayerMask Layers { get; private set; }

    [field: Header("Air Movement")]
    [field: SerializeField] public float JumpForce { get; private set; }
    [field: SerializeField] public float MaxFallSpeed { get; private set; }
    [field: SerializeField] public float FallAcceleration { get; private set; }
    [field: SerializeField] public float AirAcceleration { get; private set; }
    [field: SerializeField] public float AirDeceleration { get; private set; }

    [field: Header("Jump Settings")]
    [field: SerializeField] public float CoyoteTime { get; private set; }
    [field: SerializeField] public float JumpBufferTime { get; private set; }
    [field: SerializeField] public float JumpPeakTime { get; private set; }
    [field: SerializeField] public float JumpPeakThreshold { get; private set; }
    [field: SerializeField] public float JumpEndEarlyGravityModifier { get; private set; }
}