using UnityEngine;
using UnityEngine.SceneManagement;

// TEMPORARY, for testing: when Play is pressed in the editor, the world starts as if these had already happened,
// e.g. the Terrible Knight beaten so the Hub townsfolk (and Beatrice's shop) are out, and the hero starts out
// carrying the listed items and some euros. Loading a save replaces the flags and items with the save's own. Editor only,
// never in a build. Delete this file when done testing.
public static class TemporaryTestFlags
{
#if UNITY_EDITOR
    private static readonly string[] Flags =
    {
        "terrible_knight",
    };

    // Item Ids given to the hero in the first scene of the run, e.g. the water gem for Munshena.
    private static readonly string[] Items =
    {
        "water_gem",
        "heart_key",
    };

    // Abilities the hero starts the run with, e.g. the power attack.
    private static readonly HeroAbility[] Abilities =
    {
        HeroAbility.SpecialAttack,
    };

    // Level the hero starts the run at (with full health and mana), e.g. to stand a chance against a boss. 1 or less
    // leaves the level alone.
    private const int StartLevel = 19;

    // Euros the hero starts the run with, e.g. to try out the shop.
    private const int Money = 1000;

    // Spawn point the hero starts the run at, when the scene Play started in has it, e.g. a room being tested.
    // Other scenes start as usual. Leave empty to start where the scene puts the hero.
    private const string StartAtSpawn = "Room11_LeftBottom";

    // After WorldState clears itself, before the first scene's objects wake up and check the flags.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        foreach (string flag in Flags) WorldState.Set(flag);
        SceneManager.sceneLoaded += GiveItems;
        Debug.LogWarning($"TemporaryTestFlags set: {string.Join(", ", Flags)}; items: {string.Join(", ", Items)}; abilities: {string.Join(", ", Abilities)}; {Money} €; level {StartLevel}. Delete Assets/Scripts/Save/TemporaryTestFlags.cs when done testing.");
    }

    // Only once, in the scene Play started in: later scenes carry the inventory over by themselves.
    private static void GiveItems(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= GiveItems;

        var hero = Object.FindFirstObjectByType<HeroController>();
        if (hero == null || hero.Inventory == null) return;

        foreach (string id in Items)
        {
            ItemDefinition item = ItemDatabase.Find(id);
            if (item != null && hero.Inventory.Count(item) == 0) hero.Inventory.Add(item);
        }
        hero.Inventory.AddMoney(Money);
        foreach (HeroAbility ability in Abilities) hero.Stats.UnlockAbility(ability);

        if (StartLevel > hero.Stats.Level)
        {
            HeroSaveData stats = hero.Stats.CaptureState();
            stats.level = StartLevel;
            stats.experience = 0;
            stats.health = int.MaxValue;
            stats.mana = int.MaxValue;
            hero.Stats.RestoreState(stats);
        }

        // Before the rooms' Start, so the room the hero is placed in becomes the current one.
        SpawnPoint spawn = string.IsNullOrEmpty(StartAtSpawn) ? null : SpawnPoint.Find(StartAtSpawn);
        if (spawn != null) hero.PlaceAt(spawn.transform.position, spawn.Facing);
    }
#endif
}
