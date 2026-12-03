using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A message over a darkened screen with one button under it, drawn at the menu canvas's scale. The button is a copy of
// a menu button, and the message takes that button's font, size and colour, so the popup looks like the menu around it.
// The dark backdrop catches every click, so nothing behind it can be pressed until the button is.
public class NoticePopup : MonoBehaviour
{
    private const int SortingOrder = 20;
    private static readonly Vector2 MenuResolution = new Vector2(1920f, 1080f);
    private static readonly Color BackdropColor = new Color(0f, 0f, 0f, 0.6f);
    private const float TextWidth = 1000f;
    private const float ButtonGap = 40f;

    private static NoticePopup instance;

    public static bool IsOpen => instance != null;

    private Button button;
    private GameObject previousSelection;
    private Action onClose;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance()
    {
        instance = null;
    }

    public static void Show(string message, GameObject buttonTemplate, string buttonLabel = "OK", Action onClose = null)
    {
        if (buttonTemplate == null)
        {
            Debug.LogError("NoticePopup needs a menu button to copy for its own button.");
            return;
        }

        if (instance != null) instance.Close();

        var canvasObject = new GameObject("Notice Popup", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        instance = canvasObject.AddComponent<NoticePopup>();
        instance.Build(message, buttonTemplate, buttonLabel);
        instance.onClose = onClose;
    }

    private void Build(string message, GameObject buttonTemplate, string buttonLabel)
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = MenuResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var backdrop = new GameObject("Backdrop", typeof(RectTransform)).AddComponent<Image>();
        backdrop.rectTransform.SetParent(transform, false);
        backdrop.rectTransform.anchorMin = Vector2.zero;
        backdrop.rectTransform.anchorMax = Vector2.one;
        backdrop.rectTransform.offsetMin = backdrop.rectTransform.offsetMax = Vector2.zero;
        backdrop.color = BackdropColor;

        button = Instantiate(buttonTemplate, transform).GetComponent<Button>();
        button.name = buttonLabel;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(Close);
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var buttonRect = (RectTransform)button.transform;
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 1f);
        buttonRect.anchoredPosition = new Vector2(0f, -ButtonGap / 2f);

        TMP_Text buttonText = button.GetComponentInChildren<TMP_Text>();
        buttonText.text = buttonLabel;

        var text = new GameObject("Message", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(transform, false);
        text.font = buttonText.font;
        text.fontSharedMaterial = buttonText.fontSharedMaterial;
        text.fontSize = buttonText.fontSize;
        text.color = buttonText.color;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        text.text = message;
        float height = Mathf.Ceil(text.GetPreferredValues(message, TextWidth, 0f).y);
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.sizeDelta = new Vector2(TextWidth, height);
        text.rectTransform.anchoredPosition = new Vector2(0f, ButtonGap / 2f);

        EventSystem events = EventSystem.current;
        if (events != null)
        {
            previousSelection = events.currentSelectedGameObject;
            events.SetSelectedGameObject(button.gameObject);
        }
    }

    // Clicking the backdrop clears the selection, so keep the button picked for Enter and the gamepad.
    private void Update()
    {
        if (instance != this) return;

        EventSystem events = EventSystem.current;
        if (events != null && events.currentSelectedGameObject != button.gameObject)
            events.SetSelectedGameObject(button.gameObject);
    }

    private void Close()
    {
        if (instance == this) instance = null;

        EventSystem events = EventSystem.current;
        if (events != null)
            events.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);

        Destroy(gameObject);
        onClose?.Invoke();
    }
}
