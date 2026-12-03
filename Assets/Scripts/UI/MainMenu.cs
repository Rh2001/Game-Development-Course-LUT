using UnityEngine;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private string firstScene = "Intro";
    [SerializeField] private string creditsScene = "Credits";
    [SerializeField] private Button continueButton;
    [SerializeField] private int slot;
    [Tooltip("In web builds, where there's nothing to quit to, the notice it shows copies this button for its OK button.")]
    [SerializeField] private GameObject quitButton;

    private const string WebQuitNotice =
        "Due to a limitation with Unity, the quit button only works on the Windows builds of the game and not WebGL.";

    private void Start()
    {
        if (continueButton != null)
            continueButton.interactable = SaveSystem.HasSave(slot);
    }

    public void NewGame()
    {
        WorldState.Clear();
        ScreenFader.LoadScene(firstScene);
    }

    public void Continue()
    {
        if (ScreenFader.IsBusy) return;

        if (!SaveSystem.LoadGame(slot) && continueButton != null)
            continueButton.interactable = false;
    }

    public void OpenCredits()
    {
        if (ScreenFader.IsBusy) return;
        ScreenFader.LoadScene(creditsScene);
    }

    public void Quit()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        NoticePopup.Show(WebQuitNotice, quitButton);
#elif UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
