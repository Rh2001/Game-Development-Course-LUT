using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SaveSystem
{
    public const int SaveVersion = 1;

    private static GameSaveData pendingLoad;

    public static string SaveFolder => Path.Combine(Application.persistentDataPath, "Saves");

    private static string SlotPath(int slot) => Path.Combine(SaveFolder, $"slot{slot}.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        pendingLoad = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static bool HasSave(int slot = 0)
    {
        return JsonFile.Exists(SlotPath(slot));
    }

    public static bool TryGetSave(int slot, out GameSaveData data)
    {
        return JsonFile.TryRead(SlotPath(slot), out data);
    }

    public static bool SaveGame(int slot = 0)
    {
        var hero = UnityEngine.Object.FindFirstObjectByType<HeroController>();
        if (hero == null)
        {
            Debug.LogWarning("Save failed: no hero in the scene.");
            return false;
        }

        var data = new GameSaveData
        {
            version = SaveVersion,
            savedAt = DateTime.Now.ToString("o"),
            scene = hero.gameObject.scene.name,
            position = hero.transform.position,
            facing = hero.Facing,
            hero = hero.Stats.CaptureState(),
            inventory = hero.Inventory.CaptureState(),
        };

        try
        {
            JsonFile.Write(SlotPath(slot), data);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"Save failed: {e.Message}");
            return false;
        }
    }

    public static bool LoadGame(int slot = 0)
    {
        if (ScreenFader.IsBusy || !TryGetSave(slot, out GameSaveData data)) return false;

        pendingLoad = data;
        ScreenFader.LoadScene(data.scene);
        return true;
    }

    public static void DeleteSave(int slot = 0)
    {
        JsonFile.Delete(SlotPath(slot));
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (pendingLoad == null) return;

        GameSaveData data = pendingLoad;
        pendingLoad = null;

        var hero = UnityEngine.Object.FindFirstObjectByType<HeroController>();
        if (hero == null)
        {
            Debug.LogWarning($"Loaded scene {scene.name} has no hero to restore.");
            return;
        }

        hero.Stats.RestoreState(data.hero);
        hero.Inventory.RestoreState(data.inventory);
        hero.PlaceAt(data.position, data.facing);
    }
}
