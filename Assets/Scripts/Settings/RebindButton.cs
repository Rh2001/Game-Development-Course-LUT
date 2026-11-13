using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class RebindButton : MonoBehaviour
{
    [SerializeField] private InputActionReference action;
    [SerializeField] private int bindingIndex;
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text bindingLabel;
    [SerializeField] private TMP_Text actionLabel;
    [SerializeField] private string displayName;

    private InputActionRebindingExtensions.RebindingOperation rebindOperation;

    private InputAction Action =>
        action == null ? null : InputSystem.actions.FindAction(action.action.id);

    private void OnEnable()
    {
        InputBindingStorage.BindingsChanged += RefreshLabel;
        if (button != null) button.onClick.AddListener(StartRebind);
        RefreshLabel();
    }

    private void OnDisable()
    {
        InputBindingStorage.BindingsChanged -= RefreshLabel;
        if (button != null) button.onClick.RemoveListener(StartRebind);
        CleanUp();
    }

    private void StartRebind()
    {
        InputAction inputAction = Action;
        if (inputAction == null || bindingIndex < 0 || bindingIndex >= inputAction.bindings.Count)
        {
            Debug.LogWarning($"{name}: Action or binding index is not set up correctly.", this);
            return;
        }

        CleanUp();

        // The Input System refuses to rebind an enabled action.
        bool wasEnabled = inputAction.enabled;
        inputAction.Disable();

        bindingLabel.text = "Press a key...";

        rebindOperation = inputAction.PerformInteractiveRebinding(bindingIndex)
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Pointer>/position")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(_ => Finish(inputAction, wasEnabled, saved: true))
            .OnCancel(_ => Finish(inputAction, wasEnabled, saved: false))
            .Start();
    }

    private void Finish(InputAction inputAction, bool wasEnabled, bool saved)
    {
        CleanUp();
        if (wasEnabled) inputAction.Enable();

        if (saved)
            InputBindingStorage.Save();
        else
            RefreshLabel();
    }

    private void RefreshLabel()
    {
        InputAction inputAction = Action;
        if (inputAction == null) return;

        if (actionLabel != null)
            actionLabel.text = string.IsNullOrEmpty(displayName) ? inputAction.name : displayName;

        if (bindingLabel != null && bindingIndex >= 0 && bindingIndex < inputAction.bindings.Count)
            bindingLabel.text = inputAction.GetBindingDisplayString(bindingIndex);
    }

    private void CleanUp()
    {
        rebindOperation?.Dispose();
        rebindOperation = null;
    }
}
