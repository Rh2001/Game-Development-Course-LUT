using System.IO;
using UnityEngine;

public static class GameSettings
{
    private static SettingsData data;

    private static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json");

    public static SettingsData Data
    {
        get
        {
            if (data == null) Load();
            return data;
        }
    }

    public static void Load()
    {
        if (!JsonFile.TryRead(FilePath, out data))
            data = new SettingsData();
    }

    public static void Save()
    {
        try
        {
            JsonFile.Write(FilePath, Data);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Saving settings failed: {e.Message}");
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyDisplaySettings()
    {
        Load();

        // In a browser the page sets the size, and fullscreen can only start from a click.
        if (Application.platform == RuntimePlatform.WebGLPlayer) return;

        if (data.resolutionWidth > 0 && data.resolutionHeight > 0)
        {
            FullScreenMode mode = data.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.SetResolution(data.resolutionWidth, data.resolutionHeight, mode);
        }
    }
}
