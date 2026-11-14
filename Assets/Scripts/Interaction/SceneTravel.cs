using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneTravel
{
    private static HeroSaveData pendingHero;
    private static InventorySaveData pendingInventory;
    private static string pendingSpawn;
    private static bool travelling;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        pendingHero = null;
        pendingInventory = null;
        pendingSpawn = null;
        travelling = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static bool Travel(HeroController hero, string sceneName, string spawnId)
    {
        if (travelling || ScreenFader.IsBusy) return false;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Scene '{sceneName}' can't be loaded. Add it to File > Build Profiles > Scene List.");
            return false;
        }

        pendingHero = hero.Stats.CaptureState();
        pendingInventory = hero.Inventory.CaptureState();
        pendingSpawn = spawnId;
        travelling = true;

        hero.SetInputEnabled(false);
        ScreenFader.LoadScene(sceneName);
        return true;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!travelling) return;
        travelling = false;

        var hero = Object.FindFirstObjectByType<HeroController>();
        if (hero == null)
        {
            Debug.LogWarning($"Scene '{scene.name}' has no hero to carry stats into.");
            return;
        }

        hero.Stats.RestoreState(pendingHero);
        hero.Inventory.RestoreState(pendingInventory);

        SpawnPoint spawn = SpawnPoint.Find(pendingSpawn);
        if (spawn != null)
            hero.PlaceAt(spawn.transform.position, spawn.Facing);
        else
            Debug.LogWarning($"Scene '{scene.name}' has no SpawnPoint with id '{pendingSpawn}'. The hero stays where it was placed.");
    }
}
