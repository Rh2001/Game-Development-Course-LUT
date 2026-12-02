using System;
using System.IO;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// Where web builds keep the save and settings files: the browser's localStorage (Plugins/WebGL/BrowserStorage.jslib).
// Unity's own file storage in a browser is named after the page's address, which itch.io changes with every upload,
// and only reaches the browser's storage some time after a write, so saves could vanish. Each file is stored under
// the game's name plus its path inside persistentDataPath, since every itch.io game shares the same storage.
public static class BrowserStorage
{
#if UNITY_WEBGL && !UNITY_EDITOR
    public static bool Available => true;

    [DllImport("__Internal")] private static extern string BrowserStorage_Get(string key);
    [DllImport("__Internal")] private static extern int BrowserStorage_Set(string key, string value);
    [DllImport("__Internal")] private static extern void BrowserStorage_Remove(string key);
#else
    public static bool Available => false;

    private static string BrowserStorage_Get(string key) => null;
    private static int BrowserStorage_Set(string key, string value) => 0;
    private static void BrowserStorage_Remove(string key) { }
#endif

    public static string Read(string path) => BrowserStorage_Get(Key(path));

    public static bool Write(string path, string text) => BrowserStorage_Set(Key(path), text) != 0;

    public static void Delete(string path) => BrowserStorage_Remove(Key(path));

    private static string Key(string path)
    {
        string root = Application.persistentDataPath;
        string name = path.StartsWith(root, StringComparison.Ordinal) ? path.Substring(root.Length) : Path.GetFileName(path);
        return Application.productName + "/" + name.Replace('\\', '/').TrimStart('/');
    }
}
