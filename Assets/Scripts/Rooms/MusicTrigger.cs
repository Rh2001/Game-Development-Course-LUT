using UnityEngine;

// When the hero passes through, fades the music over to this trigger's track, e.g. boss music at an arena entrance,
// or fades it out to silence. Uses the same fades as room music. Walking into another room afterwards hands the
// music back to that room, and the trigger is ready to fire again on the next visit.
[RequireComponent(typeof(BoxCollider2D))]
public class MusicTrigger : MonoBehaviour
{
    [Tooltip("Fade whatever is playing out to silence instead of switching tracks, the same way a room's Silence Music does, e.g. an eerie quiet stretch before a second trigger starts the boss music. Music and the loop points are ignored while this is on.")]
    [SerializeField] private bool silence;

    [Tooltip("Music to switch to. Leave empty to fade back to the level's own music instead, e.g. once the boss is beaten.")]
    [SerializeField] private AudioClip music;

    [Tooltip("Volume of this music.")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

    [Tooltip("Seconds the current music takes to fade out and this one to fade in (or, when silencing, just to fade out).")]
    [SerializeField] private float fadeTime = 1.5f;

    [Tooltip("Only switch once per visit to the room the trigger is in: passing through again does nothing until the hero leaves that room and comes back. Off switches on every pass.")]
    [SerializeField] private bool onlyOnce = true;

    [Tooltip("Only switch while this object is in the level, e.g. the boss: if it never spawned (beaten in the save file) or has been destroyed since, the trigger does nothing. Leave empty to always switch.")]
    [SerializeField] private GameObject onlyWhilePresent;

    [Header("Loop Points")]
    [Tooltip("Off: the music loops the whole clip. On: it plays the intro once, then loops between Loop Start and Loop End.")]
    [SerializeField] private bool useLoopPoints;

    [Tooltip("Sample where the loop starts. The music plays from the very beginning once (the intro), then jumps back here every time it reaches Loop End. Only used when Use Loop Points is on.")]
    [SerializeField, Min(0)] private int loopStartSample;

    [Tooltip("Sample where the loop ends and jumps back to Loop Start. Anything after it (usually a fading tail) never plays. Only used when Use Loop Points is on.")]
    [SerializeField, Min(0)] private int loopEndSample;

    private bool used;
    private bool needsObject;
    private Transform objectParent;
    private string objectName;
    private Room room;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    // Noted while the object still exists: once it's destroyed, the field reads as empty.
    private void Awake()
    {
        if (onlyWhilePresent == null) return;

        needsObject = true;
        objectParent = onlyWhilePresent.transform.parent;
        objectName = WorldState.BaseName(onlyWhilePresent.name);
    }

    // Loading a long track the moment the hero walks in can stall the switch, so load it with the scene.
    private void Start()
    {
        room = FindRoom();
        if (!silence && music != null) music.LoadAudioData();
    }

    private void OnEnable()
    {
        Room.Left += OnRoomLeft;
    }

    private void OnDisable()
    {
        Room.Left -= OnRoomLeft;
    }

    private Room FindRoom()
    {
        Room parent = GetComponentInParent<Room>();
        if (parent != null) return parent;

        Vector2 center = GetComponent<BoxCollider2D>().bounds.center;
        foreach (Room candidate in FindObjectsByType<Room>(FindObjectsSortMode.None))
        {
            if (candidate.CameraBounds != null && candidate.CameraBounds.OverlapPoint(center)) return candidate;
        }
        return null;
    }

    private void OnRoomLeft(Room left)
    {
        if (room == null || left == room) used = false;
    }

    private bool ObjectPresent()
    {
        if (!needsObject) return true;
        if (onlyWhilePresent == null) onlyWhilePresent = FindReplacement();
        return onlyWhilePresent != null && onlyWhilePresent.activeInHierarchy;
    }

    // Rooms that respawn their enemies swap them for copies of the same name under the same parent.
    private GameObject FindReplacement()
    {
        if (objectParent == null) return null;

        foreach (Transform child in objectParent)
        {
            if (child.gameObject.activeInHierarchy && WorldState.BaseName(child.name) == objectName) return child.gameObject;
        }
        return null;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (used && onlyOnce) return;
        if (!ObjectPresent()) return;
        if (other.attachedRigidbody == null || other.attachedRigidbody.GetComponent<HeroController>() == null) return;

        used = true;
        if (silence)
        {
            MusicDirector.Silence(fadeTime, false);
            return;
        }

        MusicDirector.Play(music, volume, fadeTime, false,
            useLoopPoints ? loopStartSample : 0, useLoopPoints ? loopEndSample : 0);
    }

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider2D>();
        if (box == null) return;

        Gizmos.color = silence ? new Color(0.6f, 0.6f, 0.7f, 0.8f) : new Color(1f, 0.3f, 0.8f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
    }
}
