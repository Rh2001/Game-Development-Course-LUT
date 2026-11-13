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
    [SerializeField] private Toggle fullscreenToggle;

    [Header("Audio")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Slider sfxSlider;

    private readonly List<Resolution> resolutions = new List<Resolution>();

    private void Start()
    {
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
