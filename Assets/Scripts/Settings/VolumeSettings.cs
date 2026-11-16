using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public class VolumeSettings : MonoBehaviour
{
    public const float MinVolume = 0.0001f;

    private const string MixerResource = "MainMixer";
    private const string MasterParameter = "MasterVolume";
    private const string SfxParameter = "SFXVolume";
    private const string SfxGroupPath = "Master/SFX";
    private const string MasterGroupPath = "Master";

    private static AudioMixer mixer;

    public static float MasterVolume => GameSettings.Data.masterVolume;
    public static float SfxVolume => GameSettings.Data.sfxVolume;

    public static AudioMixerGroup SfxGroup => FindGroup(SfxGroupPath);
    public static AudioMixerGroup MasterGroup => FindGroup(MasterGroupPath);

    private static AudioMixerGroup FindGroup(string path)
    {
        AudioMixerGroup[] groups = Mixer != null ? Mixer.FindMatchingGroups(path) : null;
        return groups != null && groups.Length > 0 ? groups[0] : null;
    }

    private static AudioMixer Mixer
    {
        get
        {
            if (mixer == null)
            {
                mixer = Resources.Load<AudioMixer>(MixerResource);
                if (mixer == null)
                    Debug.LogWarning($"No AudioMixer named {MixerResource} found in a Resources folder.");
            }
            return mixer;
        }
    }

    public static void SetMasterVolume(float value)
    {
        GameSettings.Data.masterVolume = Mathf.Clamp(value, MinVolume, 1f);
        Apply();
    }

    public static void SetSfxVolume(float value)
    {
        GameSettings.Data.sfxVolume = Mathf.Clamp(value, MinVolume, 1f);
        Apply();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateInstance()
    {
        var host = new GameObject(nameof(VolumeSettings));
        DontDestroyOnLoad(host);
        host.AddComponent<VolumeSettings>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        Apply();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(ApplyAfterFirstFrame());
    }

    // SetFloat is ignored if it runs before the mixer has finished initialising for the new scene,
    // so wait until the scene's first frame has run.
    private IEnumerator ApplyAfterFirstFrame()
    {
        yield return null;
        Apply();
    }

    private static void Apply()
    {
        if (Mixer == null) return;

        Mixer.SetFloat(MasterParameter, ToDecibels(MasterVolume));
        Mixer.SetFloat(SfxParameter, ToDecibels(SfxVolume));
    }

    // Converts 0-1 volume to decibels (-80 to 0). Clamped above 0 because log10(0) is -infinity.
    private static float ToDecibels(float volume)
    {
        return Mathf.Log10(Mathf.Max(volume, MinVolume)) * 20f;
    }
}
