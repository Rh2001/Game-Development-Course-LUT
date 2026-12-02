using System;
using UnityEngine;

// Every teleporter in the game, in every scene, so a teleporter can offer places in scenes that aren't loaded.
// A place is offered once the hero has touched its teleporter (kept in the save file), or from the start if
// it's marked Known From Start.
[CreateAssetMenu(fileName = "Teleporters", menuName = "World/Teleporter Network")]
public class TeleporterNetwork : ScriptableObject
{
    public const string ResourcePath = "Teleporters";

    [Serializable]
    public class Destination
    {
        [Tooltip("Must match the Id on that place's Teleporter.")]
        public string id = "";

        [Tooltip("Shown in the teleport menu.")]
        public string displayName = "";

        [Tooltip("Scene the teleporter is in, as named in the build's scene list.")]
        public string scene = "";

        [Tooltip("Id of the SpawnPoint where the hero lands, beside that teleporter.")]
        public string spawnId = "";

        [Tooltip("Offered before the hero has ever been there.")]
        public bool knownFromStart;
    }

    [SerializeField] private Destination[] destinations = Array.Empty<Destination>();

    private static TeleporterNetwork loaded;

    public Destination[] Destinations => destinations;

    public static TeleporterNetwork Instance
    {
        get
        {
            if (loaded == null) loaded = Resources.Load<TeleporterNetwork>(ResourcePath);
            return loaded;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        loaded = null;
    }

    public static string VisitedKey(string id) => $"teleporter:{id}";

    public static bool IsKnown(Destination destination)
    {
        return destination.knownFromStart || WorldState.IsSet(VisitedKey(destination.id));
    }

    public Destination Find(string id)
    {
        foreach (Destination destination in destinations)
        {
            if (destination != null && destination.id == id) return destination;
        }
        return null;
    }
}
