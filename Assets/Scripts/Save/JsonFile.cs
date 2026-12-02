using System;
using System.IO;
using UnityEngine;

public static class JsonFile
{
    private const string TempSuffix = ".tmp";
    private const string BackupSuffix = ".bak";

    // Writes to a temp file first and keeps the previous file as a backup,
    // so a crash mid-write can never leave a half-written save behind.
    // In a web build it goes to the browser's storage instead (see BrowserStorage), which writes in one go.
    public static void Write<T>(string path, T data)
    {
        string json = JsonUtility.ToJson(data, true);
        if (BrowserStorage.Available)
        {
            if (!BrowserStorage.Write(path, json)) throw new IOException("The browser refused to store it.");
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path));

        string temp = path + TempSuffix;
        File.WriteAllText(temp, json);

        if (File.Exists(path))
            File.Replace(temp, path, path + BackupSuffix);
        else
            File.Move(temp, path);
    }

    public static bool TryRead<T>(string path, out T data) where T : class
    {
        if (BrowserStorage.Available && TryParse(BrowserStorage.Read(path), path, out data)) return true;

        foreach (string candidate in new[] { path, path + BackupSuffix })
        {
            if (!File.Exists(candidate)) continue;

            try
            {
                if (TryParse(File.ReadAllText(candidate), candidate, out data)) return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not read {candidate}: {e.Message}");
            }
        }

        data = null;
        return false;
    }

    private static bool TryParse<T>(string json, string source, out T data) where T : class
    {
        data = null;
        if (string.IsNullOrEmpty(json)) return false;

        try
        {
            data = JsonUtility.FromJson<T>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Could not read {source}: {e.Message}");
        }
        return data != null;
    }

    public static bool Exists(string path)
    {
        if (BrowserStorage.Available && !string.IsNullOrEmpty(BrowserStorage.Read(path))) return true;
        return File.Exists(path) || File.Exists(path + BackupSuffix);
    }

    public static void Delete(string path)
    {
        if (BrowserStorage.Available) BrowserStorage.Delete(path);
        foreach (string file in new[] { path, path + BackupSuffix, path + TempSuffix })
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }
}
