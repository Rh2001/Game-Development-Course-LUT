using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Escape (or Start on a gamepad) pauses the game in any scene with the hero: everything freezes, the sound stops,
// the screen dims and a menu drawn in the UI Theme's frame and font (the same labels as item pickups) offers
// Resume, Retry From Checkpoint and Quit To Menu. Up and Down move, Jump (or Submit, or a click) picks, and
// Escape, Start, Attack or Cancel resume. Retrying and quitting ask first, since anything not saved is lost.
// It creates itself, so no scene needs it placed. It stays shut while something else has the screen, like a
// dialogue, a shop, another menu, a fade or the level up freeze.
public class PauseMenu : MonoBehaviour
{
    private const int SortingOrder = 11;     // over the HUD (10), under the confirm prompt (12) so that stays bright
    private const float RowGap = 3f;
    private const float TitleGap = 6f;
    private const float FadeTime = 0.12f;
    private const float UnselectedBrightness = 0.6f;
    private const float DimAlpha = 0.55f;

    // Retrying goes back to the last save, like dying does. Without a save it starts over in the Hub.
    private const int SaveSlot = 0;
    private const string RestartScene = "Hub";
    private const string MenuScene = "Main Menu";

    private static readonly string[] Choices = { "Resume", "Retry From Checkpoint", "Quit To Menu" };
    private const int ResumeChoice = 0, RetryChoice = 1, QuitChoice = 2;

    private static PauseMenu instance;

    public static bool IsOpen => instance != null && instance.open;

    private RectTransform canvas;
    private Image dim;
    private RectTransform panel;
    private CanvasGroup group;
    private readonly List<RectTransform> options = new List<RectTransform>();

    private bool open;
    private bool leaving;
    private bool asking;
    private bool othersBusyLastFrame;
    private int selected;
    private int changedFrame = -1;
    private int lastNavigateDirection;

    private HeroController hero;
    private bool restoreInput;
    private float pausedTimeScale = 1f;

    private InputAction up;
    private InputAction down;
    private InputAction jump;
    private InputAction attack;
    private InputAction navigate;
    private InputAction submit;
    private InputAction cancel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var root = new GameObject("Pause Menu");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<PauseMenu>();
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

        canvas = UiTheme.CreateHudCanvas("Pause Menu Canvas", SortingOrder);
        canvas.SetParent(transform, false);
        canvas.gameObject.SetActive(false);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (open || leaving) Unfreeze();
    }

    // Retrying or quitting keeps the game frozen through the fade out, so nothing can hit the hero on the way.
    // The new scene starts running normally.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!leaving) return;
        leaving = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    // After every Update, so the press that closes the menu can't also reach the hero once its input is back.
    private void LateUpdate()
    {
        UpdateFade();

        // Escape also closes other menus, so the press that shuts a shop or a list mustn't open this one too.
        bool othersBusy = OthersBusy();
        bool blocked = othersBusy || othersBusyLastFrame;
        othersBusyLastFrame = othersBusy;

        if (leaving || Time.frameCount == changedFrame) return;

        // A retry or quit question is up: it has the keys until it's answered, and the press that answers it
        // (Escape included) doesn't count here.
        if (asking)
        {
            if (!ConfirmPrompt.IsOpen)
            {
                asking = false;
                changedFrame = Time.frameCount;
            }
            return;
        }

        if (!open)
        {
            if (!blocked && PausePressed() && CanPause()) Open();
            return;
        }

        // The left mouse button is also Attack, so a click is handled first and never counts as backing out.
        bool clicked = UpdatePointer();
        bool mouseClick = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        if (clicked)
        {
            Pick(selected);
            return;
        }

        if (PausePressed() || (attack.WasPressedThisFrame() && !mouseClick) || WasPressed(cancel))
        {
            Close();
            return;
        }

        int direction = NavigateDirection();
        if (up.WasPressedThisFrame() || direction > 0) Select(selected - 1);
        else if (down.WasPressedThisFrame() || direction < 0) Select(selected + 1);

        if (jump.WasPressedThisFrame() || WasPressed(submit)) Pick(selected);
    }

    private static bool PausePressed()
    {
        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool start = Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
        return escape || start;
    }

    private static bool OthersBusy()
    {
        return Dialogue.AnyPlaying || ShopMenu.IsOpen || DestinationMenu.IsOpen || ConfirmPrompt.IsOpen || ScreenFader.IsBusy;
    }

    // Only while the hero is playing freely: not in a cutscene, an interlude, the level up freeze or dying.
    private bool CanPause()
    {
        hero = FindFirstObjectByType<HeroController>();
        if (hero == null || !hero.InputEnabled || hero.Stats.Health.IsDead) return false;
        return Time.timeScale > 0f && !SceneTravel.InInterlude;
    }

    private void Open()
    {
        open = true;
        changedFrame = Time.frameCount;

        pausedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        restoreInput = hero.InputEnabled;
        hero.SetInputEnabled(false);

        Build();
        lastNavigateDirection = 0;
        Select(ResumeChoice);
    }

    private void Close()
    {
        open = false;
        changedFrame = Time.frameCount;
        Unfreeze();
    }

    private void Unfreeze()
    {
        Time.timeScale = pausedTimeScale > 0f ? pausedTimeScale : 1f;
        AudioListener.pause = false;
        if (restoreInput && hero != null) hero.SetInputEnabled(true);
        restoreInput = false;
    }

    private void Pick(int choice)
    {
        switch (choice)
        {
            case ResumeChoice:
                Close();
                break;
            case RetryChoice:
                asking = true;
                ConfirmPrompt.Show("Go back to your last save?", yes => { if (yes) Leave(Retry); });
                break;
            case QuitChoice:
                asking = true;
                ConfirmPrompt.Show("Quit to the menu? Anything not saved is lost.", yes => { if (yes) Leave(Quit); });
                break;
        }
    }

    // The menu goes away, but the game stays frozen until the next scene has loaded.
    private void Leave(System.Action go)
    {
        open = false;
        leaving = true;
        changedFrame = Time.frameCount;
        go();
        // Nothing to load (e.g. a fade was already running): carry on playing instead of staying frozen.
        if (!ScreenFader.IsBusy)
        {
            leaving = false;
            Unfreeze();
            return;
        }
        // The next scene brings its own hero; this one's input stays off for the fade.
        restoreInput = false;
    }

    private static void Retry()
    {
        if (SaveSystem.HasSave(SaveSlot) && SaveSystem.LoadGame(SaveSlot)) return;

        // No save to go back to, so it's a fresh start: nothing opened or beaten carries over.
        WorldState.Clear();
        ScreenFader.LoadScene(RestartScene);
    }

    private static void Quit()
    {
        ScreenFader.LoadScene(MenuScene);
    }

    // ---- Drawing ----

    private void Build()
    {
        if (panel != null) Destroy(panel.gameObject);
        options.Clear();
        canvas.gameObject.SetActive(true);

        if (dim == null)
        {
            dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dim.rectTransform.SetParent(canvas, false);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            dim.raycastTarget = false;
        }

        UiTheme theme = UiTheme.Current;
        panel = (RectTransform)new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup)).transform;
        panel.SetParent(canvas, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        group = panel.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        // The choices share one width, first at the top, with the title above them; the whole stack is centred.
        float height = theme.FrameHeight;
        float width = 0f;
        foreach (string choice in Choices)
        {
            RectTransform option = theme.CreateFramedLabel(panel, choice);
            width = Mathf.Max(width, option.sizeDelta.x);
            options.Add(option);
        }

        float total = (options.Count + 1) * height + (options.Count - 1) * RowGap + TitleGap;
        float y = Mathf.Round(total / 2f);
        Place(theme.CreateFramedLabel(panel, "Paused"), y);
        y -= height + TitleGap;
        foreach (RectTransform option in options)
        {
            option.sizeDelta = new Vector2(width, height);
            Place(option, y);
            y -= height + RowGap;
        }
    }

    private static void Place(RectTransform rect, float top)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, top);
    }

    private void Select(int index)
    {
        selected = (index % options.Count + options.Count) % options.Count;
        for (int i = 0; i < options.Count; i++)
        {
            float brightness = i == selected ? 1f : UnselectedBrightness;
            var tint = new Color(brightness, brightness, brightness, 1f);
            options[i].GetComponent<Image>().color = tint;
            options[i].GetComponentInChildren<TextMeshProUGUI>().color = UiTheme.Current.TextColor * tint;
        }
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
            if (!RectTransformUtility.RectangleContainsScreenPoint(options[i], position)) continue;

            bool clicked = mouse.leftButton.wasPressedThisFrame;
            if (clicked || mouse.delta.ReadValue() != Vector2.zero) Select(i);
            return clicked;
        }
        return false;
    }

    private static bool WasPressed(InputAction action)
    {
        return action != null && action.WasPressedThisFrame();
    }

    // Unscaled, since the game itself is frozen while the menu shows.
    private void UpdateFade()
    {
        if (panel == null) return;

        float target = open ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / FadeTime);
        dim.color = new Color(0f, 0f, 0f, DimAlpha * group.alpha);
        if (target > 0f || group.alpha > 0f) return;

        Destroy(panel.gameObject);
        panel = null;
        canvas.gameObject.SetActive(false);
    }
}
