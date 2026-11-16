using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A Yes/No question drawn on the HUD in the UI Theme's frame and font.
public class ConfirmPrompt : MonoBehaviour
{
    private const int SortingOrder = 12;
    private const float BottomMargin = 28f;
    private const float RowGap = 3f;
    private const float OptionGap = 8f;
    private const float FadeTime = 0.12f;
    private const float UnselectedBrightness = 0.45f;

    private static ConfirmPrompt instance;

    public static bool IsOpen => instance != null && instance.onAnswer != null;

    private RectTransform panel;
    private CanvasGroup group;
    private RectTransform yesOption;
    private RectTransform noOption;
    private Action<bool> onAnswer;
    private bool yesSelected;
    private int openedFrame;
    private int lastNavigateDirection;

    private InputAction moveLeft;
    private InputAction moveRight;
    private InputAction navigate;
    private InputAction interact;
    private InputAction jump;
    private InputAction submit;
    private InputAction cancel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance()
    {
        instance = null;
    }

    public static void Show(string question, Action<bool> onAnswer, string yes = "Yes", string no = "No")
    {
        if (instance == null)
            instance = UiTheme.CreateHudCanvas("Confirm Prompt", SortingOrder).gameObject.AddComponent<ConfirmPrompt>();

        instance.Open(question, yes, no, onAnswer);
    }

    private void Awake()
    {
        InputActionAsset actions = InputSystem.actions;
        moveLeft = actions.FindAction("Player/MoveLeft", true);
        moveRight = actions.FindAction("Player/MoveRight", true);
        interact = actions.FindAction("Player/Interact", true);
        jump = actions.FindAction("Player/Jump", true);
        navigate = actions.FindAction("UI/Navigate", false);
        submit = actions.FindAction("UI/Submit", false);
        cancel = actions.FindAction("UI/Cancel", false);
    }

    private void Open(string question, string yes, string no, Action<bool> answer)
    {
        if (onAnswer != null) Answer(false);
        if (panel != null) Destroy(panel.gameObject);

        UiTheme theme = UiTheme.Current;
        panel = (RectTransform)new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup)).transform;
        panel.SetParent(transform, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0f, BottomMargin);
        group = panel.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        float height = theme.FrameHeight;
        Place(theme.CreateFramedLabel(panel, question), 0f, height + RowGap);

        yesOption = theme.CreateFramedLabel(panel, yes);
        noOption = theme.CreateFramedLabel(panel, no);
        float width = Mathf.Max(yesOption.sizeDelta.x, noOption.sizeDelta.x);
        yesOption.sizeDelta = noOption.sizeDelta = new Vector2(width, height);
        float spread = Mathf.Round((width + OptionGap) / 2f);
        Place(yesOption, -spread, 0f);
        Place(noOption, spread, 0f);

        onAnswer = answer;
        openedFrame = Time.frameCount;
        lastNavigateDirection = 0;
        Select(true);
    }

    private static void Place(RectTransform rect, float x, float y)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(x, y);
    }

    private void Select(bool yes)
    {
        yesSelected = yes;
        Highlight(yesOption, yes);
        Highlight(noOption, !yes);
    }

    private static void Highlight(RectTransform option, bool selected)
    {
        float brightness = selected ? 1f : UnselectedBrightness;
        var tint = new Color(brightness, brightness, brightness, 1f);
        option.GetComponent<Image>().color = tint;
        option.GetComponentInChildren<TextMeshProUGUI>().color = UiTheme.Current.TextColor * tint;
    }

    // Runs after every Update, so the button press that answers can't also reach the hero once its input is handed back.
    private void LateUpdate()
    {
        UpdateFade();
        if (onAnswer == null || Time.frameCount == openedFrame) return;

        int direction = NavigateDirection();
        if (moveLeft.WasPressedThisFrame() || direction < 0) Select(true);
        else if (moveRight.WasPressedThisFrame() || direction > 0) Select(false);

        bool clicked = UpdatePointer();

        if (clicked || interact.WasPressedThisFrame() || jump.WasPressedThisFrame() || WasPressed(submit))
            Answer(yesSelected);
        else if (WasPressed(cancel))
            Answer(false);
    }

    private int NavigateDirection()
    {
        float x = navigate != null ? navigate.ReadValue<Vector2>().x : 0f;
        int direction = x < -0.5f ? -1 : x > 0.5f ? 1 : 0;
        int pressed = direction != lastNavigateDirection ? direction : 0;
        lastNavigateDirection = direction;
        return pressed;
    }

    private bool UpdatePointer()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return false;

        Vector2 position = mouse.position.ReadValue();
        bool overYes = RectTransformUtility.RectangleContainsScreenPoint(yesOption, position);
        bool overNo = !overYes && RectTransformUtility.RectangleContainsScreenPoint(noOption, position);
        if (!overYes && !overNo) return false;

        bool clicked = mouse.leftButton.wasPressedThisFrame;
        if (clicked || mouse.delta.ReadValue() != Vector2.zero) Select(overYes);
        return clicked;
    }

    private static bool WasPressed(InputAction action)
    {
        return action != null && action.WasPressedThisFrame();
    }

    private void Answer(bool accepted)
    {
        Action<bool> callback = onAnswer;
        onAnswer = null;
        callback?.Invoke(accepted);
    }

    private void UpdateFade()
    {
        if (panel == null) return;

        float target = onAnswer != null ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / FadeTime);
        if (target > 0f || group.alpha > 0f) return;

        Destroy(panel.gameObject);
        panel = null;
    }
}
