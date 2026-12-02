using System.Collections.Generic;
using UnityEngine;

// Interact to open a list of the places the hero can teleport to: this one, every other teleporter they've
// touched (kept in the save file), and any marked Known From Start in the Teleporter Network asset.
// Picking one takes the hero there; this one is greyed out, and backing out closes the list.
[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class Teleporter : MonoBehaviour, IInteractable
{
    [Tooltip("This teleporter's entry in Resources/Teleporters.")]
    [SerializeField] private string id = "";

    [Tooltip("Title shown above the list.")]
    [SerializeField] private string title = "Teleport to";

    [Tooltip("Added after this teleporter's own name in the list.")]
    [SerializeField] private string hereSuffix = " (here)";

    [Tooltip("Played as the hero is sent off.")]
    [SerializeField] private AudioClip[] teleportSounds;

    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    [Tooltip("Stay hidden until the hero has touched at least one other teleporter.")]
    [SerializeField] private bool hiddenUntilAnotherVisited;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out InteractionPrompt _)) gameObject.AddComponent<InteractionPrompt>();
    }

    // Loading a save or arriving from another scene sets the world state before Start.
    private void Start()
    {
        if (hiddenUntilAnotherVisited) SetShown(AnotherVisited());
    }

    private bool AnotherVisited()
    {
        TeleporterNetwork network = TeleporterNetwork.Instance;
        if (network == null) return false;

        foreach (TeleporterNetwork.Destination destination in network.Destinations)
        {
            if (destination != null && destination.id != id && WorldState.IsSet(TeleporterNetwork.VisitedKey(destination.id)))
                return true;
        }
        return false;
    }

    private void SetShown(bool shown)
    {
        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>(true)) part.enabled = shown;
        foreach (Collider2D area in GetComponents<Collider2D>()) area.enabled = shown;
        if (TryGetComponent(out InteractionPrompt prompt)) prompt.enabled = shown;
        if (TryGetComponent(out SaveObelisk look)) look.enabled = shown;
    }

    public void Interact(HeroController hero)
    {
        if (DestinationMenu.IsOpen || ScreenFader.IsBusy) return;

        TeleporterNetwork network = TeleporterNetwork.Instance;
        if (network == null || network.Find(id) == null)
        {
            Debug.LogWarning($"{name}: no entry '{id}' in Resources/{TeleporterNetwork.ResourcePath}, so it can't teleport.", this);
            return;
        }

        WorldState.Set(TeleporterNetwork.VisitedKey(id));

        var places = new List<TeleporterNetwork.Destination>();
        var labels = new List<string>();
        int here = 0;
        foreach (TeleporterNetwork.Destination destination in network.Destinations)
        {
            if (destination == null || !TeleporterNetwork.IsKnown(destination)) continue;
            if (destination.id == id) here = places.Count;
            places.Add(destination);
            labels.Add(destination.id == id ? destination.displayName + hereSuffix : destination.displayName);
        }

        // The hero's own stop is shown greyed out and can't be picked; the list starts on the next one.
        hero.SetInputEnabled(false);
        DestinationMenu.Show(title, labels, here + 1, picked =>
        {
            if (hero == null) return;
            if (picked < 0 || places[picked].id == id)
            {
                hero.SetInputEnabled(true);
                return;
            }
            Go(hero, places[picked]);
        }, new[] { here });
    }

    private void Go(HeroController hero, TeleporterNetwork.Destination destination)
    {
        PlaySound();

        if (destination.scene != gameObject.scene.name)
        {
            if (!SceneTravel.Travel(hero, destination.scene, destination.spawnId)) hero.SetInputEnabled(true);
            return;
        }

        // Another teleporter in this same scene: fade out, move the hero and the camera's room, fade back in.
        SpawnPoint spawn = SpawnPoint.Find(destination.spawnId);
        if (spawn == null)
        {
            Debug.LogWarning($"{name}: no SpawnPoint '{destination.spawnId}' in this scene for '{destination.id}'.", this);
            hero.SetInputEnabled(true);
            return;
        }

        bool started = ScreenFader.FadeAndRun(() =>
        {
            Room target = spawn.GetComponentInParent<Room>();
            if (target != null && Room.Current != target)
            {
                if (Room.Current != null) Room.Current.Leave();
                hero.PlaceAt(spawn.transform.position, spawn.Facing);
                target.Enter();
            }
            else
            {
                hero.PlaceAt(spawn.transform.position, spawn.Facing);
            }
        }, () => { if (hero != null) hero.SetInputEnabled(true); });

        if (!started) hero.SetInputEnabled(true);
    }

    private void PlaySound()
    {
        // Kept through the scene change, so it plays on as the hero arrives.
        Sfx.PlayDetached(teleportSounds, Vector3.zero, volume, "Teleport Sound", true);
    }
}
