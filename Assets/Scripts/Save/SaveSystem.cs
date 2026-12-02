using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SaveSystem
{
    public const int SaveVersion = 3;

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

    // Without a room, the save records the room the hero is currently in.
    public static bool SaveGame(int slot = 0, Room room = null)
    {
        if (room == null) room = Room.Current;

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
            room = room != null ? room.name : "",
            character = hero.CharacterId,
            position = hero.transform.position,
            facing = hero.Facing,
            hero = hero.Stats.CaptureState(),
            inventory = hero.Inventory.CaptureState(),
            world = WorldState.CaptureState(),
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

        if (!Application.CanStreamedLevelBeLoaded(data.scene))
        {
            Debug.LogError($"The save is in scene '{data.scene}', which can't be loaded. Add it to File > Build Profiles > Scene List.");
            return false;
        }

        // Restored before the scene loads so objects can check it as early as Awake, and again once it has
        // loaded in case anything in the old scene changed it during the fade.
        WorldState.RestoreState(data.world);
        pendingLoad = data;
        ScreenFader.LoadScene(data.scene);
        return true;
    }

    public static void DeleteSave(int slot = 0)
    {
        JsonFile.Delete(SlotPath(slot));
    }

    // The saved spot, unless the room has since been moved and it no longer lies inside it: then the room's save
    // point, or failing that its nearest spawn point, so the hero isn't dropped into empty space.
    private static Vector2 SafePosition(Room room, Vector2 saved)
    {
        if (room == null || room.CameraBounds == null) return saved;
        Bounds area = room.CameraBounds.bounds;
        if (saved.x >= area.min.x && saved.x <= area.max.x && saved.y >= area.min.y && saved.y <= area.max.y) return saved;

        var obelisk = room.GetComponentInChildren<SaveObelisk>(true);
        if (obelisk != null) return obelisk.transform.position;

        Vector2 best = saved;
        float bestDistance = float.MaxValue;
        foreach (SpawnPoint spawn in room.GetComponentsInChildren<SpawnPoint>(true))
        {
            float distance = ((Vector2)spawn.transform.position - saved).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = spawn.transform.position; }
        }
        return best;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (pendingLoad == null) return;

        GameSaveData data = pendingLoad;
        pendingLoad = null;

        // Saves made before the world was recorded have none, which leaves everything as the scene has it.
        WorldState.RestoreState(data.world);

        var hero = UnityEngine.Object.FindFirstObjectByType<HeroController>();
        if (hero == null)
        {
            Debug.LogWarning($"Loaded scene {scene.name} has no hero to restore.");
            return;
        }

        // Saves made before characters were recorded have none, and keep the scene's own hero.
        hero = CharacterRoster.Ensure(hero, data.character);
        hero.Stats.RestoreState(data.hero);
        hero.Inventory.RestoreState(data.inventory);
        Room room = Room.Find(data.room);
        hero.PlaceAt(SafePosition(room, data.position), data.facing);

        // Runs before the rooms' Start, so the saved room wins over any other room the hero happens to overlap.
        if (room != null)
            room.Enter();
        else if (!string.IsNullOrEmpty(data.room))
            Debug.LogWarning($"The save was made in room '{data.room}', but scene '{scene.name}' has no Room by that name. The room is picked from where the hero stands instead.");
    }
}
