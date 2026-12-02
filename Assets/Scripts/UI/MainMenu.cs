using UnityEngine;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private string firstScene = "Intro";
    [SerializeField] private string creditsScene = "Credits";
    [SerializeField] private Button continueButton;
    [SerializeField] private int slot;
    [Tooltip("Hidden in web builds, where there's nothing to quit to.")]
    [SerializeField] private GameObject quitButton;

    private void Start()
    {
        if (quitButton != null && Application.platform == RuntimePlatform.WebGLPlayer)
            quitButton.SetActive(false);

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
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
