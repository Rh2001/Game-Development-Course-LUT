using UnityEngine;

// When the hero passes through, fades the music over to this trigger's track, e.g. boss music at an arena entrance.
// Uses the same fades as room music. Walking into another room afterwards hands the music back to that room.
[RequireComponent(typeof(BoxCollider2D))]
public class MusicTrigger : MonoBehaviour
{
    [Tooltip("Music to switch to. Leave empty to fade back to the level's own music instead, e.g. once the boss is beaten.")]
    [SerializeField] private AudioClip music;

    [Tooltip("Volume of this music.")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

    [Tooltip("Seconds the current music takes to fade out and this one to fade in.")]
    [SerializeField] private float fadeTime = 1.5f;

    [Tooltip("Only switch the first time the hero passes through. Off switches again on every pass, e.g. after the hero left and the room music took over.")]
    [SerializeField] private bool onlyOnce = true;

    [Header("Loop Points")]
    [Tooltip("Off: the music loops the whole clip. On: it plays the intro once, then loops between Loop Start and Loop End.")]
    [SerializeField] private bool useLoopPoints;

    [Tooltip("Sample where the loop starts. The music plays from the very beginning once (the intro), then jumps back here every time it reaches Loop End. Only used when Use Loop Points is on.")]
    [SerializeField, Min(0)] private int loopStartSample;

    [Tooltip("Sample where the loop ends and jumps back to Loop Start. Anything after it (usually a fading tail) never plays. Only used when Use Loop Points is on.")]
    [SerializeField, Min(0)] private int loopEndSample;

    private bool used;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    // Loading a long track the moment the hero walks in can stall the switch, so load it with the scene.
    private void Start()
    {
        if (music != null) music.LoadAudioData();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (used && onlyOnce) return;
        if (other.attachedRigidbody == null || other.attachedRigidbody.GetComponent<HeroController>() == null) return;

        used = true;
        MusicDirector.Play(music, volume, fadeTime, false,
            useLoopPoints ? loopStartSample : 0, useLoopPoints ? loopEndSample : 0);
    }

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider2D>();
        if (box == null) return;

        Gizmos.color = new Color(1f, 0.3f, 0.8f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
    }
}
