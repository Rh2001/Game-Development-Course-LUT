using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

// A slab of wall that slides up out of a doorway to open it and back down to close it, rumbling as it goes. It slides
// into the wall above and out of sight: everything drawn under Door is cut off outside the doorway.
//
// Open() and Close() move it, e.g. from a lever or the dialogue before a boss fight. It can remember being opened
// (Save Id), and it can open by itself once a boss is beaten (Boss).
public class SlidingGate : MonoBehaviour
{
    [Tooltip("The part that moves: the blocks drawn in the doorway and the collider that blocks it.")]
    [SerializeField] private Transform door;

    [Tooltip("Size of the doorway, in units, centred on this object.")]
    [SerializeField] private Vector2 doorway = new Vector2(1.6f, 5.6f);

    [Tooltip("Starts open, slid up into the wall.")]
    [SerializeField] private bool startsOpen;

    [Tooltip("Seconds the door takes to slide all the way.")]
    [SerializeField, Min(0.05f)] private float moveTime = 1.2f;

    [Tooltip("How far it jitters sideways while it moves, in units.")]
    [SerializeField, Min(0f)] private float shake = 0.04f;

    [Header("Remembering")]
    [Tooltip("Name being opened is saved under.")]
    [SerializeField] private string saveId = "";

    [Tooltip("Opens by itself once this boss is beaten.")]
    [SerializeField] private GameObject boss;

    [Header("Sound")]
    [SerializeField] private AudioMixerGroup output;
    [Tooltip("Looped while the door moves.")]
    [SerializeField] private AudioClip moveLoop;
    [SerializeField, Range(0f, 1f)] private float moveVolume = 0.6f;
    [Tooltip("Played when the door slams shut.")]
    [SerializeField] private AudioClip closedSound;
    [Tooltip("Played when the door is all the way open.")]
    [SerializeField] private AudioClip openedSound;
    [SerializeField, Range(0f, 1f)] private float endVolume = 0.8f;

    public bool IsOpen { get; private set; }
    public bool IsMoving => moving != null;

    private Collider2D[] blockers;
    private AudioSource loopSource;
    private AudioSource oneShotSource;
    private Coroutine moving;
    private string bossKey;
    private float openness;   // 0 closed, 1 open

    private float Rise => doorway.y;

#if UNITY_EDITOR
    private void Reset()
    {
        moveLoop = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound Effects/drawbridge_chain_loop.wav");
        closedSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound Effects/drawbridge_slam.wav");
        openedSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound Effects/drawbridge_lever.wav");
    }
#endif

    private void Awake()
    {
        blockers = door.GetComponentsInChildren<Collider2D>(true);

        // Cuts the door off outside the doorway, so it seems to slide into the wall.
        var maskObject = new GameObject("Doorway Mask");
        maskObject.transform.SetParent(transform, false);
        var mask = maskObject.AddComponent<SpriteMask>();
        var white = Texture2D.whiteTexture;
        mask.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        Vector3 scale = transform.lossyScale;
        maskObject.transform.localScale = new Vector3(doorway.x / Mathf.Max(0.0001f, scale.x), doorway.y / Mathf.Max(0.0001f, scale.y), 1f);
        foreach (SpriteRenderer part in door.GetComponentsInChildren<SpriteRenderer>(true))
            part.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        AudioMixerGroup group = output != null ? output : VolumeSettings.SfxGroup;
        loopSource = gameObject.AddComponent<AudioSource>();
        loopSource.playOnAwake = false; loopSource.loop = true; loopSource.clip = moveLoop; loopSource.outputAudioMixerGroup = group;
        oneShotSource = gameObject.AddComponent<AudioSource>();
        oneShotSource.playOnAwake = false; oneShotSource.outputAudioMixerGroup = group;

        var enemy = boss != null ? boss.GetComponent<Enemy>() : null;
        if (enemy != null) bossKey = enemy.DefeatKey;

        bool open = startsOpen || Remembered() || BossBeaten();
        SetOpenness(open ? 1f : 0f);
        IsOpen = open;
    }

    private bool Remembered() => !string.IsNullOrEmpty(saveId) && WorldState.IsSet(saveId);
    private bool BossBeaten() => !string.IsNullOrEmpty(bossKey) && WorldState.IsSet(bossKey);

    private void Update()
    {
        // Also follows its twin: another gate with the same Save Id (the far side of the same doorway) opened by a lever.
        if (!IsOpen && moving == null && (BossBeaten() || Remembered())) Open();
    }

    public void Open()
    {
        if (IsOpen && moving == null) return;
        IsOpen = true;
        if (!string.IsNullOrEmpty(saveId)) WorldState.Set(saveId);
        Move(1f);
    }

    public void Close()
    {
        if (!IsOpen && moving == null) return;
        IsOpen = false;
        Move(0f);
    }

    private void Move(float target)
    {
        if (moving != null) StopCoroutine(moving);
        moving = StartCoroutine(Slide(target));
    }

    private IEnumerator Slide(float target)
    {
        // Blocks the way the moment it starts to close, and frees it only once it's all the way up.
        if (target < 0.5f) SetBlocking(true);
        if (moveLoop != null) { loopSource.volume = moveVolume; loopSource.Play(); }

        float speed = 1f / moveTime;
        while (!Mathf.Approximately(openness, target))
        {
            openness = Mathf.MoveTowards(openness, target, speed * Time.deltaTime);
            SetOpenness(openness, true);
            yield return null;
        }
        SetOpenness(target);
        loopSource.Stop();

        AudioClip end = target < 0.5f ? closedSound : openedSound;
        if (end != null) oneShotSource.PlayOneShot(end, endVolume);
        moving = null;
    }

    private void SetOpenness(float value, bool jitter = false)
    {
        openness = value;
        // Eased, so it starts and stops heavily.
        float eased = value * value * (3f - 2f * value);
        float x = jitter ? Random.Range(-shake, shake) : 0f;
        door.localPosition = new Vector3(x / Mathf.Max(0.0001f, transform.lossyScale.x), eased * Rise / Mathf.Max(0.0001f, transform.lossyScale.y), 0f);
        if (value >= 1f) SetBlocking(false);
        else if (value <= 0f) SetBlocking(true);
    }

    private void SetBlocking(bool blocking)
    {
        foreach (Collider2D c in blockers) c.enabled = blocking;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.8f);
        Gizmos.DrawWireCube(transform.position, doorway);
    }
}
