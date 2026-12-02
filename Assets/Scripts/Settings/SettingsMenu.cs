using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class SettingsMenu : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject[] hideWhileOpen;

    [Header("Display")]
    [SerializeField] private TMP_Dropdown resolutionDropdown;
    [Tooltip("The heading above the resolution dropdown, hidden with it in web builds, where the browser sets the size.")]
    [SerializeField] private RectTransform resolutionLabel;
    [SerializeField] private Toggle fullscreenToggle;

    [Header("Audio")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Slider sfxSlider;

    private readonly List<Resolution> resolutions = new List<Resolution>();

    private void Start()
    {
        if (Application.platform == RuntimePlatform.WebGLPlayer) RemoveResolution();
        SetUpResolutions();
        SetUpFullscreen();
        SetUpVolume();

        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    public void OpenSettings()
    {
        settingsPanel.SetActive(true);
        SetHidden(true);
    }

    public void CloseSettings()
    {
        settingsPanel.SetActive(false);
        SetHidden(false);
        GameSettings.Save();
    }

    private void SetHidden(bool hidden)
    {
        foreach (GameObject obj in hideWhileOpen)
        {
            if (obj != null) obj.SetActive(!hidden);
        }
    }

    public void ResetControls()
    {
        InputBindingStorage.ResetAll();
    }

    // In a browser the page decides the game's size, so the resolution choice goes, and everything below it in the
    // same column moves up into its place.
    private void RemoveResolution()
    {
        if (resolutionDropdown == null) return;

        var dropdown = (RectTransform)resolutionDropdown.transform;
        RectTransform top = resolutionLabel != null ? resolutionLabel : dropdown;
        float column = dropdown.anchoredPosition.x;
        float below = dropdown.anchoredPosition.y;

        RectTransform next = null;
        foreach (RectTransform item in dropdown.parent)
        {
            if (!InColumnBelow(item, column, below)) continue;
            if (next == null || item.anchoredPosition.y > next.anchoredPosition.y) next = item;
        }

        if (next != null)
        {
            float shift = top.anchoredPosition.y - next.anchoredPosition.y;
            foreach (RectTransform item in dropdown.parent)
            {
                if (InColumnBelow(item, column, below)) item.anchoredPosition += new Vector2(0f, shift);
            }
        }

        dropdown.gameObject.SetActive(false);
        if (resolutionLabel != null) resolutionLabel.gameObject.SetActive(false);
        resolutionDropdown = null;
    }

    private static bool InColumnBelow(RectTransform item, float column, float y)
    {
        return Mathf.Abs(item.anchoredPosition.x - column) < 1f && item.anchoredPosition.y < y - 1f;
    }

    private void SetUpResolutions()
    {
        if (resolutionDropdown == null) return;

        resolutions.Clear();
        var seen = new HashSet<(int, int)>();
        foreach (Resolution r in Screen.resolutions)
        {
            if (seen.Add((r.width, r.height)))
                resolutions.Add(r);
        }

        var options = new List<string>();
        int currentIndex = 0;
        for (int i = 0; i < resolutions.Count; i++)
        {
            options.Add($"{resolutions[i].width} x {resolutions[i].height}");
            if (resolutions[i].width == Screen.width && resolutions[i].height == Screen.height)
                currentIndex = i;
        }

        resolutionDropdown.ClearOptions();
        resolutionDropdown.AddOptions(options);
        resolutionDropdown.SetValueWithoutNotify(currentIndex);
        resolutionDropdown.RefreshShownValue();
        resolutionDropdown.onValueChanged.AddListener(SetResolution);
    }

    private void SetResolution(int index)
    {
        Resolution r = resolutions[index];
        Screen.SetResolution(r.width, r.height, Screen.fullScreenMode);
        GameSettings.Data.resolutionWidth = r.width;
        GameSettings.Data.resolutionHeight = r.height;
        GameSettings.Save();
    }

    private void SetUpFullscreen()
    {
        if (fullscreenToggle == null) return;

        fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
        fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
    }

    private void SetFullscreen(bool isFullscreen)
    {
        Screen.fullScreenMode = isFullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        GameSettings.Data.fullscreen = isFullscreen;
        GameSettings.Save();
    }

    private void SetUpVolume()
    {
        SetUpSlider(volumeSlider, VolumeSettings.MasterVolume, VolumeSettings.SetMasterVolume);
        SetUpSlider(sfxSlider, VolumeSettings.SfxVolume, VolumeSettings.SetSfxVolume);
    }

    private static void SetUpSlider(Slider slider, float value, UnityAction<float> onChanged)
    {
        if (slider == null) return;

        slider.minValue = VolumeSettings.MinVolume;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(onChanged);
    }
}
