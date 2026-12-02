using System;
using System.Collections.Generic;
using UnityEngine;

// One-off changes to the world, like a barrier that's been opened. Kept for the whole play session, written
// into the save file, and checked by objects when their scene loads so they're put back the way they were left.
public static class WorldState
{
    private static readonly HashSet<string> flags = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        flags.Clear();
    }

    public static bool IsSet(string id) => !string.IsNullOrEmpty(id) && flags.Contains(id);

    // A key for an object placed in a scene, made from its scene and place in the hierarchy. Renaming or
    // moving the object gives it a different key, which forgets anything saved under the old one.
    // Copies keep the original's key, e.g. enemies a room respawns from templates.
    public static string SceneKey(string kind, Component owner)
    {
        Transform at = owner.transform;
        string path = BaseName(at.name);
        for (Transform parent = at.parent; parent != null; parent = parent.parent) path = $"{BaseName(parent.name)}/{path}";
        return $"{kind}:{owner.gameObject.scene.name}/{path}";
    }

    public static string BaseName(string name) => name.Replace("(Clone)", "").Trim();

    public static void Set(string id)
    {
        if (!string.IsNullOrEmpty(id)) flags.Add(id);
    }

    public static void Unset(string id)
    {
        if (!string.IsNullOrEmpty(id)) flags.Remove(id);
    }

    public static void Clear()
    {
        flags.Clear();
    }

    public static WorldSaveData CaptureState()
    {
        var data = new WorldSaveData();
        data.flags.AddRange(flags);
        data.flags.Sort(StringComparer.Ordinal);
        return data;
    }

    public static void RestoreState(WorldSaveData data)
    {
        flags.Clear();
        if (data == null || data.flags == null) return;
        foreach (string id in data.flags) Set(id);
    }
}
