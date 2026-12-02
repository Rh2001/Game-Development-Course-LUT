using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Plays a Dialogue when the hero walks in. The hero stops where they are (finishing a jump first) and turns to
// face whoever they're talking to, then gets control back when the dialogue ends. Can switch the music then,
// and On Finished can start anything else, e.g. a boss fight or a gate closing.
[RequireComponent(typeof(BoxCollider2D))]
public class DialogueTrigger : MonoBehaviour
{
    [Tooltip("The conversation to play.")]
    [SerializeField] private Dialogue dialogue;

    [System.Serializable]
    public class CharacterDialogue
    {
        [Tooltip("The playable character this conversation is for.")]
        public string characterId = "";
        public Dialogue dialogue;
    }

    [Tooltip("A different conversation for particular playable characters.")]
    [SerializeField] private CharacterDialogue[] perCharacter = new CharacterDialogue[0];

    [Tooltip("Stop the hero and take away their control until the dialogue ends.")]
    [SerializeField] private bool stopHero = true;

    [Tooltip("The hero turns to face this before the dialogue starts.")]
    [SerializeField] private Transform faceTowards;

    [Tooltip("Longest the hero is given to land and slow down before the dialogue starts anyway, in seconds.")]
    [SerializeField, Min(0f)] private float settleTime = 1.5f;

    [Header("When It Plays")]
    [Tooltip("Only play while this object is in the level: if it never spawned or has gone since, walking in does nothing.")]
    [SerializeField] private GameObject onlyWhilePresent;

    [Tooltip("Only play once per visit to the room the trigger is in: it's ready again after the hero leaves that room and comes back.")]
    [SerializeField] private bool oncePerVisit = true;

    [Tooltip("Only ever play once: that it played is kept in the save file.")]
    [SerializeField] private bool onlyOnceEver;

    [Tooltip("Name the 'already played' flag is saved under when Only Once Ever is on.")]
    [SerializeField] private string saveId = "";

    [Header("After The Dialogue")]
    [Tooltip("Music to fade over to when the dialogue ends.")]
    [SerializeField] private AudioClip music;

    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;

    [Tooltip("Seconds the current music takes to fade out and the new one to fade in.")]
    [SerializeField, Min(0f)] private float musicFadeTime = 1f;

    [Tooltip("Plays the intro once, then loops between Loop Start and Loop End instead of the whole clip.")]
    [SerializeField] private bool useLoopPoints;

    [SerializeField, Min(0)] private int loopStartSample;
    [SerializeField, Min(0)] private int loopEndSample;

    [Tooltip("Called when the dialogue ends and the hero has control again.")]
    [SerializeField] private UnityEvent onFinished = new UnityEvent();

    public bool IsRunning { get; private set; }

    private bool usedThisVisit;
    private bool needsObject;
    private Room room;

    private string SaveKey => !string.IsNullOrEmpty(saveId) ? saveId : WorldState.SceneKey("dialogue", this);

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    // Noted while the object still exists: once it's destroyed (a boss beaten in the save), the field reads as empty.
    private void Awake()
    {
        if (dialogue == null) dialogue = GetComponent<Dialogue>();
        needsObject = onlyWhilePresent != null;
    }

    private void Start()
    {
        room = GetComponentInParent<Room>();
        if (music != null) music.LoadAudioData();
    }

    private void OnEnable()
    {
        Room.Left += OnRoomLeft;
    }

    private void OnDisable()
    {
        Room.Left -= OnRoomLeft;
    }

    private void OnRoomLeft(Room left)
    {
        if (room == null || left == room) usedThisVisit = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsRunning || dialogue == null) return;
        if (other.attachedRigidbody == null) return;

        var hero = other.attachedRigidbody.GetComponent<HeroController>();
        if (hero == null || hero.Stats.Health.IsDead) return;
        if (needsObject && (onlyWhilePresent == null || !onlyWhilePresent.activeInHierarchy)) return;
        if (onlyOnceEver ? WorldState.IsSet(SaveKey) : oncePerVisit && usedThisVisit) return;

        usedThisVisit = true;
        if (onlyOnceEver) WorldState.Set(SaveKey);
        StartCoroutine(Run(hero));
    }

    private IEnumerator Run(HeroController hero)
    {
        IsRunning = true;

        Dialogue chosen = dialogue;
        foreach (CharacterDialogue option in perCharacter)
            if (option != null && option.dialogue != null && option.characterId == hero.CharacterId) chosen = option.dialogue;

        bool done = false;
        if (stopHero) chosen.PlayCutscene(faceTowards, () => done = true, settleTime);
        else chosen.Play(() => done = true);
        while (!done) yield return null;

        if (music != null)
            MusicDirector.Play(music, musicVolume, musicFadeTime, false, useLoopPoints ? loopStartSample : 0, useLoopPoints ? loopEndSample : 0);

        IsRunning = false;
        onFinished.Invoke();
    }

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider2D>();
        if (box == null) return;

        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
    }
}
