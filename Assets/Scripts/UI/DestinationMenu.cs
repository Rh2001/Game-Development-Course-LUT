using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A list of choices drawn on the HUD in the UI Theme's frame and font (the same labels as item pickups), with a
// title above. Up and Down move, Jump (or Submit) picks, Attack (or Cancel) backs out.
// Interact isn't used inside the list: it shares a key with Up for some players, so it would pick while moving.
// Disabled choices, like the place the hero is standing at, are greyed out and can't be picked.
public class DestinationMenu : MonoBehaviour
{
    private const int SortingOrder = 12;
    private const float BottomMargin = 28f;
    private const float RowGap = 3f;
    private const float TitleGap = 6f;
    private const float FadeTime = 0.12f;
    private const float UnselectedBrightness = 0.6f;
    private const float DisabledBrightness = 0.3f;

    private static DestinationMenu instance;

    public static bool IsOpen => instance != null && instance.onPicked != null;

    private RectTransform panel;
    private CanvasGroup group;
    private readonly List<RectTransform> options = new List<RectTransform>();
    private readonly HashSet<int> disabled = new HashSet<int>();
    private Action<int> onPicked;
    private int selected = -1;
    private int openedFrame;
    private int lastNavigateDirection;

    private InputAction up;
    private InputAction down;
    private InputAction navigate;
    private InputAction jump;
    private InputAction attack;
    private InputAction submit;
    private InputAction cancel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance()
    {
        instance = null;
    }

    // onPicked gets the index of the chosen option, or -1 if the player backed out. Options listed in
    // disabledOptions are shown greyed out and skipped over.
    public static void Show(string title, IList<string> choices, int startAt, Action<int> onPicked, ICollection<int> disabledOptions = null)
    {
        if (instance == null)
            instance = UiTheme.CreateHudCanvas("Destination Menu", SortingOrder).gameObject.AddComponent<DestinationMenu>();

        instance.Open(title, choices, startAt, onPicked, disabledOptions);
    }

    private void Awake()
    {
        InputActionAsset actions = InputSystem.actions;
        up = actions.FindAction("Player/LookUp", true);
        down = actions.FindAction("Player/Crouch", true);
        jump = actions.FindAction("Player/Jump", true);
        attack = actions.FindAction("Player/Attack", true);
        navigate = actions.FindAction("UI/Navigate", false);
        submit = actions.FindAction("UI/Submit", false);
        cancel = actions.FindAction("UI/Cancel", false);
    }

    private void Open(string title, IList<string> choices, int startAt, Action<int> picked, ICollection<int> disabledOptions)
    {
        if (onPicked != null) Pick(-1);
        if (panel != null) Destroy(panel.gameObject);
        options.Clear();
        disabled.Clear();
        if (disabledOptions != null) disabled.UnionWith(disabledOptions);

        UiTheme theme = UiTheme.Current;
        panel = (RectTransform)new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup)).transform;
        panel.SetParent(transform, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0f, BottomMargin);
        group = panel.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        // From the bottom up: the choices (sharing one width, the first at the top), then the title.
        float height = theme.FrameHeight;
        const float bottom = 0f;

        float width = 0f;
        foreach (string choice in choices)
        {
            RectTransform option = theme.CreateFramedLabel(panel, choice);
            width = Mathf.Max(width, option.sizeDelta.x);
            options.Add(option);
        }
        for (int i = 0; i < options.Count; i++)
        {
            options[i].sizeDelta = new Vector2(width, height);
            Place(options[i], bottom + (options.Count - 1 - i) * (height + RowGap));
        }
        Place(theme.CreateFramedLabel(panel, title), bottom + options.Count * (height + RowGap) + TitleGap - RowGap);

        onPicked = picked;
        openedFrame = Time.frameCount;
        lastNavigateDirection = 0;
        selected = -1;
        Select(Mathf.Clamp(startAt, 0, Mathf.Max(0, options.Count - 1)), 1);
    }

    private static void Place(RectTransform rect, float y)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, y);
    }

    // Moves to index, or on past disabled options in the given direction. With nothing to pick, nothing is selected.
    private void Select(int index, int direction)
    {
        selected = -1;
        for (int step = 0; step < options.Count; step++)
        {
            int candidate = ((index + step * direction) % options.Count + options.Count) % options.Count;
            if (disabled.Contains(candidate)) continue;
            selected = candidate;
            break;
        }
        for (int i = 0; i < options.Count; i++) Highlight(options[i], i == selected, disabled.Contains(i));
    }

    private static void Highlight(RectTransform option, bool on, bool off)
    {
        float brightness = off ? DisabledBrightness : on ? 1f : UnselectedBrightness;
        var tint = new Color(brightness, brightness, brightness, 1f);
        option.GetComponent<Image>().color = tint;
        option.GetComponentInChildren<TextMeshProUGUI>().color = UiTheme.Current.TextColor * tint;
    }

    // Runs after every Update, so the button press that picks can't also reach the hero once its input is handed back.
    private void LateUpdate()
    {
        UpdateFade();
        if (onPicked == null || Time.frameCount == openedFrame) return;

        int direction = NavigateDirection();
        if (selected >= 0 && (up.WasPressedThisFrame() || direction > 0)) Select(selected - 1, -1);
        else if (selected >= 0 && (down.WasPressedThisFrame() || direction < 0)) Select(selected + 1, 1);

        bool clicked = UpdatePointer();

        if (selected >= 0 && (clicked || jump.WasPressedThisFrame() || WasPressed(submit)))
            Pick(selected);
        else if (attack.WasPressedThisFrame() || WasPressed(cancel))
            Pick(-1);
    }

    private int NavigateDirection()
    {
        float y = navigate != null ? navigate.ReadValue<Vector2>().y : 0f;
        int direction = y < -0.5f ? -1 : y > 0.5f ? 1 : 0;
        int pressed = direction != lastNavigateDirection ? direction : 0;
        lastNavigateDirection = direction;
        return pressed;
    }

    private bool UpdatePointer()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return false;

        Vector2 position = mouse.position.ReadValue();
        for (int i = 0; i < options.Count; i++)
        {
            if (disabled.Contains(i) || !RectTransformUtility.RectangleContainsScreenPoint(options[i], position)) continue;

            bool clicked = mouse.leftButton.wasPressedThisFrame;
            if (clicked || mouse.delta.ReadValue() != Vector2.zero) Select(i, 1);
            return clicked;
        }
        return false;
    }

    private static bool WasPressed(InputAction action)
    {
        return action != null && action.WasPressedThisFrame();
    }

    private void Pick(int index)
    {
        Action<int> callback = onPicked;
        onPicked = null;
        callback?.Invoke(index);
    }

    private void UpdateFade()
    {
        if (panel == null) return;

        float target = onPicked != null ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / FadeTime);
        if (target > 0f || group.alpha > 0f) return;

        Destroy(panel.gameObject);
        panel = null;
    }
}
