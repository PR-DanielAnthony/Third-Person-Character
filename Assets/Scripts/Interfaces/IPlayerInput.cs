using UnityEngine;

public interface IPlayerInput
{
    public Vector2 Movement { get; }
    public bool Jump { get; }
    public bool JumpHeld { get; }
    public bool JumpReleased { get; }
    public bool Action { get; }
}