using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneTravel
{
    private static HeroSaveData pendingHero;
    private static InventorySaveData pendingInventory;
    private static string pendingCharacter;
    private static string pendingSpawn;
    private static bool travelling;
    private static string onwardScene;
    private static bool inInterlude;

    // The chapter the interlude scene should show, while one is on the way. Null otherwise.
    public static string InterludeChapter { get; private set; }

    // True while an interlude plays partway through a journey; it should call ContinueJourney when it's done.
    public static bool InInterlude => inInterlude;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        pendingHero = null;
        pendingInventory = null;
        pendingCharacter = null;
        pendingSpawn = null;
        travelling = false;
        onwardScene = null;
        inInterlude = false;
        InterludeChapter = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static bool Travel(HeroController hero, string sceneName, string spawnId)
    {
        if (travelling || ScreenFader.IsBusy || !CanLoad(sceneName)) return false;

        Depart(hero, spawnId);
        ScreenFader.LoadScene(sceneName);
        return true;
    }

    // Goes to an interlude scene first, showing the given chapter, and on to the target scene once it's done.
    // The hero's state is held through the interlude, which has no hero of its own.
    public static bool TravelThroughInterlude(HeroController hero, string interludeScene, string chapter, string sceneName, string spawnId)
    {
        if (travelling || ScreenFader.IsBusy || !CanLoad(sceneName) || !CanLoad(interludeScene)) return false;

        Depart(hero, spawnId);
        onwardScene = sceneName;
        inInterlude = true;
        InterludeChapter = chapter;
        ScreenFader.LoadScene(interludeScene);
        return true;
    }

    public static void ContinueJourney()
    {
        if (!inInterlude) return;

        inInterlude = false;
        InterludeChapter = null;
        ScreenFader.LoadScene(onwardScene);
        onwardScene = null;
    }

    private static bool CanLoad(string sceneName)
    {
        if (Application.CanStreamedLevelBeLoaded(sceneName)) return true;

        Debug.LogError($"Scene '{sceneName}' can't be loaded. Add it to File > Build Profiles > Scene List.");
        return false;
    }

    private static void Depart(HeroController hero, string spawnId)
    {
        pendingHero = hero.Stats.CaptureState();
        pendingInventory = hero.Inventory.CaptureState();
        pendingCharacter = hero.CharacterId;
        pendingSpawn = spawnId;
        travelling = true;
        hero.SetInputEnabled(false);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!travelling || inInterlude) return;
        travelling = false;

        var hero = Object.FindFirstObjectByType<HeroController>();
        if (hero == null)
        {
            Debug.LogWarning($"Scene '{scene.name}' has no hero to carry stats into.");
            return;
        }

        hero = CharacterRoster.Ensure(hero, pendingCharacter);
        hero.Stats.RestoreState(pendingHero);
        hero.Inventory.RestoreState(pendingInventory);

        SpawnPoint spawn = SpawnPoint.Find(pendingSpawn);
        if (spawn != null)
            hero.PlaceAt(spawn.transform.position, spawn.Facing);
        else
            Debug.LogWarning($"Scene '{scene.name}' has no SpawnPoint with id '{pendingSpawn}'. The hero stays where it was placed.");
    }
}
