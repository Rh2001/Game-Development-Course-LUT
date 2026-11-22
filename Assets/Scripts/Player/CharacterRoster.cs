using System;
using Unity.Cinemachine;
using UnityEngine;

// The playable characters, by the Character Id on their HeroController. Lets a save file or scene change put
// the right character in place of whichever hero the scene was built with.
[CreateAssetMenu(fileName = "Characters", menuName = "Player/Character Roster")]
public class CharacterRoster : ScriptableObject
{
    public const string ResourcePath = "Characters";

    [Serializable]
    private class Entry
    {
        [Tooltip("Must match the Character Id on the prefab's HeroController.")]
        public string id = "";

        [Tooltip("The character's prefab, with a HeroController on it.")]
        public HeroController prefab = null;
    }

    [SerializeField] private Entry[] characters = Array.Empty<Entry>();

    private static CharacterRoster loaded;

    private static CharacterRoster Instance
    {
        get
        {
            if (loaded == null) loaded = Resources.Load<CharacterRoster>(ResourcePath);
            return loaded;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        loaded = null;
    }

    // Replaces the scene's hero with the given character, standing where they stood and facing the same way.
    // Returns the hero to use from now on: the new one, or the same one if it already is that character
    // (or the character can't be found, which is logged).
    public static HeroController Ensure(HeroController current, string characterId)
    {
        if (current == null || string.IsNullOrEmpty(characterId) || current.CharacterId == characterId) return current;

        HeroController prefab = Instance != null ? Instance.Find(characterId) : null;
        if (prefab == null)
        {
            Debug.LogWarning($"No playable character '{characterId}' in Resources/{ResourcePath}, so the scene's '{current.CharacterId}' is kept.");
            return current;
        }

        Transform old = current.transform;
        HeroController spawned = Instantiate(prefab, old.position, old.rotation, old.parent);
        spawned.name = prefab.name;
        spawned.PlaceAt(old.position, current.Facing);

        // Hidden straight away so anything looking for the hero this frame finds the new one; removed at the end of it.
        current.gameObject.SetActive(false);
        Destroy(current.gameObject);

        foreach (CinemachineCamera virtualCamera in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            if (virtualCamera.Follow == old) virtualCamera.Follow = spawned.transform;
            if (virtualCamera.LookAt == old) virtualCamera.LookAt = spawned.transform;
        }
        return spawned;
    }

    private HeroController Find(string id)
    {
        foreach (Entry entry in characters)
        {
            if (entry != null && entry.id == id && entry.prefab != null) return entry.prefab;
        }
        return null;
    }
}
