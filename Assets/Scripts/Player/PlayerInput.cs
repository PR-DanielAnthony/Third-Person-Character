using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PlayerInput : MonoBehaviour, IPlayerInput
{
    public Vector2 Movement
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return movement.ReadValue<Vector2>();
#else
            float x = Input.GetAxis("Horizontal");
            float y = Input.GetAxis("Vertical");
            return new Vector2(x, y);
#endif
        }
    }

    public bool Jump
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return jump.WasPressedThisFrame();
#else
            return Input.GetKeyDown(KeyCode.Space);
#endif
        }
    }

    public bool JumpHeld
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return jump.IsPressed();
#else
            return Input.GetKey(KeyCode.Space);
#endif
        }
    }

    public bool JumpReleased
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return jump.WasReleasedThisFrame();
#else
            return Input.GetKeyUp(KeyCode.Space);
#endif
        }
    }

    public bool Action
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return action.WasPressedThisFrame();
#else
            return Input.GetKeyDown(KeyCode.X);
#endif
        }
    }

#if ENABLE_INPUT_SYSTEM
    private InputSystem_Actions actions;
    private InputAction movement;
    private InputAction jump;
    private InputAction action;

    private void Awake()
    {
        actions = new InputSystem_Actions();
        movement = actions.Player.Move;
        jump = actions.Player.Jump;
        action = actions.Player.Attack;
    }

    private void OnEnable() => actions.Enable();

    private void OnDisable() => actions.Disable();
#endif
}