using System;
using System.IO;
using UnityEngine;

public static class JsonFile
{
    private const string TempSuffix = ".tmp";
    private const string BackupSuffix = ".bak";

    // Writes to a temp file first and keeps the previous file as a backup,
    // so a crash mid-write can never leave a half-written save behind.
    public static void Write<T>(string path, T data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        string temp = path + TempSuffix;
        File.WriteAllText(temp, JsonUtility.ToJson(data, true));

        if (File.Exists(path))
            File.Replace(temp, path, path + BackupSuffix);
        else
            File.Move(temp, path);
    }

    public static bool TryRead<T>(string path, out T data) where T : class
    {
        foreach (string candidate in new[] { path, path + BackupSuffix })
        {
            if (!File.Exists(candidate)) continue;

            try
            {
                data = JsonUtility.FromJson<T>(File.ReadAllText(candidate));
                if (data != null) return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not read {candidate}: {e.Message}");
            }
        }

        data = null;
        return false;
    }

    public static bool Exists(string path)
    {
        return File.Exists(path) || File.Exists(path + BackupSuffix);
    }

    public static void Delete(string path)
    {
        File.Delete(path);
        File.Delete(path + BackupSuffix);
        File.Delete(path + TempSuffix);
    }
}
