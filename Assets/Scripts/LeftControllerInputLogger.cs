using UnityEngine;
using UnityEngine.InputSystem;

public class LeftControllerInputLogger : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float pressThreshold = 0.5f;
    [SerializeField, Range(0f, 1f)] private float stickDeadzone = 0.15f;
    [SerializeField, Range(0.01f, 1f)] private float stickLogDelta = 0.1f;

    private InputAction _triggerAction;
    private InputAction _gripAction;
    private InputAction _primaryButtonAction;   // X
    private InputAction _secondaryButtonAction; // Y
    private InputAction _thumbstickAction;

    private bool _triggerWasPressed;
    private bool _gripWasPressed;
    private bool _primaryWasPressed;
    private bool _secondaryWasPressed;
    private bool _stickWasActive;
    private Vector2 _lastLoggedStick;

    private void OnEnable()
    {
        _triggerAction = CreateValueAction("LeftIndexTrigger", "<XRController>{LeftHand}/trigger", "Axis");
        _gripAction = CreateValueAction("LeftGrip", "<XRController>{LeftHand}/grip", "Axis");
        _primaryButtonAction = CreateValueAction("LeftX", "<XRController>{LeftHand}/primaryButton", "Button");
        _secondaryButtonAction = CreateValueAction("LeftY", "<XRController>{LeftHand}/secondaryButton", "Button");
        _thumbstickAction = CreateValueAction("LeftThumbstick", "<XRController>{LeftHand}/thumbstick", "Vector2");
    }

    private void OnDisable()
    {
        DisposeAction(ref _triggerAction);
        DisposeAction(ref _gripAction);
        DisposeAction(ref _primaryButtonAction);
        DisposeAction(ref _secondaryButtonAction);
        DisposeAction(ref _thumbstickAction);
    }

    private void Update()
    {
        EvaluateButton(_triggerAction, "LeftIndexTrigger", ref _triggerWasPressed);
        EvaluateButton(_gripAction, "LeftGrip", ref _gripWasPressed);
        EvaluateButton(_primaryButtonAction, "LeftX", ref _primaryWasPressed);
        EvaluateButton(_secondaryButtonAction, "LeftY", ref _secondaryWasPressed);
        EvaluateThumbstick(_thumbstickAction, "LeftThumbstick", ref _stickWasActive);
    }

    private static InputAction CreateValueAction(string name, string binding, string expectedControlType)
    {
        var action = new InputAction(name, InputActionType.Value, binding, expectedControlType: expectedControlType);
        action.Enable();
        return action;
    }

    private static void DisposeAction(ref InputAction action)
    {
        action?.Disable();
        action?.Dispose();
        action = null;
    }

    private void EvaluateButton(InputAction action, string label, ref bool wasPressed)
    {
        if (action == null) return;

        float value = action.ReadValue<float>();
        bool pressed = value >= pressThreshold;

        if (pressed && !wasPressed)
            Debug.Log($"[{label}] Pressed (value={value:F2})");
        else if (!pressed && wasPressed)
            Debug.Log($"[{label}] Released (value={value:F2})");

        wasPressed = pressed;
    }

    private void EvaluateThumbstick(InputAction action, string label, ref bool wasActive)
    {
        if (action == null) return;

        Vector2 value = action.ReadValue<Vector2>();
        bool active = value.magnitude >= stickDeadzone;

        if (active)
        {
            // Log only when the stick moved meaningfully since the last log (avoids per-frame flooding).
            if (!wasActive || Vector2.Distance(value, _lastLoggedStick) >= stickLogDelta)
            {
                Debug.Log($"[{label}] ({value.x:F2}, {value.y:F2})");
                _lastLoggedStick = value;
            }
        }
        else if (wasActive)
        {
            Debug.Log($"[{label}] (0.00, 0.00)");
            _lastLoggedStick = Vector2.zero;
        }

        wasActive = active;
    }
}
