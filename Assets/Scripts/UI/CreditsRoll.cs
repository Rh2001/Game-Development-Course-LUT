using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// The credits: a column of text that rolls up the screen, read from a plain text file so it's easy to edit.
//   ## Heading      a section title (Art, Music...)
//   # Role          what someone did, or the name of a pack
//   Name            who did it
//   > link          a small grey line under it, e.g. where the pack comes from
//   (blank line)    a gap
// Holding Jump, Attack or Submit rolls it faster; Cancel or Escape goes back to the main menu, as does reaching the end.
public class CreditsRoll : MonoBehaviour
{
    [SerializeField] private TextAsset credits;
    [SerializeField] private TMP_Text text;
    [Tooltip("Scene to go back to.")]
    [SerializeField] private string menuScene = "Main Menu";

    [Header("Rolling")]
    [Tooltip("Speed the text rolls up, in canvas pixels per second.")]
    [SerializeField] private float speed = 70f;
    [Tooltip("How much faster it rolls while Jump, Attack or Submit is held.")]
    [SerializeField] private float fastForward = 5f;
    [Tooltip("Seconds before it starts rolling.")]
    [SerializeField] private float startDelay = 1f;
    [Tooltip("Seconds the screen stays empty after the last line has gone before returning to the menu.")]
    [SerializeField] private float endDelay = 2.5f;

    [Header("Look")]
    [SerializeField] private float headingSize = 72f;
    [SerializeField] private float roleSize = 34f;
    [SerializeField] private float nameSize = 44f;
    [SerializeField] private float linkSize = 22f;
    [SerializeField] private Color headingColor = new Color(0.85f, 0.25f, 0.3f);
    [SerializeField] private Color roleColor = new Color(0.75f, 0.68f, 0.85f);
    [SerializeField] private Color nameColor = Color.white;
    [SerializeField] private Color linkColor = new Color(0.55f, 0.55f, 0.6f);
    [Tooltip("Font for the role and name lines.")]
    [SerializeField] private TMP_FontAsset nameFont;
    [Tooltip("Font for the link lines, which need to be plainly legible.")]
    [SerializeField] private TMP_FontAsset linkFont;

    private InputAction[] hurry;
    private InputAction[] leave;
    private bool leaving;

    private void Awake()
    {
        InputActionAsset actions = InputSystem.actions;
        hurry = new[] { actions?.FindAction("Player/Jump"), actions?.FindAction("Player/Attack"), actions?.FindAction("UI/Submit") };
        leave = new[] { actions?.FindAction("UI/Cancel") };
    }

    private void Start()
    {
        // <font> tags find fonts registered here, wherever the font assets live.
        if (nameFont != null) MaterialReferenceManager.AddFontAsset(nameFont);
        if (linkFont != null) MaterialReferenceManager.AddFontAsset(linkFont);
        text.text = Build(credits != null ? credits.text : "");
        text.ForceMeshUpdate();
        StartCoroutine(Roll());
    }

    private string Build(string source)
    {
        string Font(TMP_FontAsset font, string line) => font != null ? $"<font=\"{font.name}\">{line}</font>" : line;
        string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        var sb = new StringBuilder();
        foreach (string raw in source.Replace("\r", "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) sb.Append($"<size={roleSize * 0.6f}> </size>\n");
            else if (line.StartsWith("## ")) sb.Append($"\n<size={headingSize}><color=#{Hex(headingColor)}>{line.Substring(3)}</color></size>\n\n");
            else if (line.StartsWith("# ")) sb.Append(Font(nameFont, $"<size={roleSize}><color=#{Hex(roleColor)}>{line.Substring(2)}</color></size>") + "\n");
            else if (line.StartsWith("> ")) sb.Append(Font(linkFont, $"<size={linkSize}><color=#{Hex(linkColor)}>{line.Substring(2)}</color></size>") + "\n");
            else sb.Append(Font(nameFont, $"<size={nameSize}><color=#{Hex(nameColor)}>{line}</color></size>") + "\n");
        }
        return sb.ToString();
    }

    // The text starts just below the bottom of the screen and rolls up until its last line has passed the top.
    private IEnumerator Roll()
    {
        RectTransform column = text.rectTransform;
        RectTransform view = (RectTransform)column.parent;
        float height = text.preferredHeight;
        column.sizeDelta = new Vector2(column.sizeDelta.x, height);
        float start = -height, end = view.rect.height;
        column.anchoredPosition = new Vector2(column.anchoredPosition.x, start);

        for (float t = 0f; t < startDelay && !leaving; t += Time.unscaledDeltaTime) yield return null;
        while (!leaving && column.anchoredPosition.y < end)
        {
            float rate = Held(hurry) ? speed * fastForward : speed;
            column.anchoredPosition += new Vector2(0f, rate * Time.unscaledDeltaTime);
            yield return null;
        }
        for (float t = 0f; t < endDelay && !leaving; t += Time.unscaledDeltaTime) yield return null;
        Leave();
    }

    private void Update()
    {
        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (escape || Pressed(leave)) Leave();
    }

    private void Leave()
    {
        if (leaving || ScreenFader.IsBusy) return;
        leaving = true;
        ScreenFader.LoadScene(menuScene);
    }

    private static bool Held(InputAction[] actions)
    {
        foreach (InputAction a in actions) if (a != null && a.IsPressed()) return true;
        return false;
    }

    private static bool Pressed(InputAction[] actions)
    {
        foreach (InputAction a in actions) if (a != null && a.WasPressedThisFrame()) return true;
        return false;
    }
}
