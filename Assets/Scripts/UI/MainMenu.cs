using UnityEngine;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private string firstScene = "Intro";
    [SerializeField] private Button continueButton;
    [SerializeField] private int slot;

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

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
