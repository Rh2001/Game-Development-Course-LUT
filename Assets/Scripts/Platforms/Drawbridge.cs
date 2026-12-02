using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

[DisallowMultipleComponent]
public class Drawbridge : MonoBehaviour
{
    private enum Phase
    {
        Resting,
        Moving,
        Bouncing,
    }

    private enum Motion
    {
        Swing,
        Drop,
    }

    [Header("Parts")]
    [Tooltip("Holds the post, deck and pulley.")]
    [SerializeField] private Transform body;

    [Tooltip("The deck. It turns around its own pivot, which sits on the hinge.")]
    [SerializeField] private Transform deck;

    [Tooltip("The deck's solid collider.")]
    [SerializeField] private BoxCollider2D deckCollider;

    [Tooltip("Point on the deck the chain is fixed to.")]
    [SerializeField] private Transform chainEnd;

    [Tooltip("Shows the pulley wheel.")]
    [SerializeField] private SpriteRenderer pulley;

    [Tooltip("The pulley's frames, each turned a little further.")]
    [SerializeField] private Sprite[] pulleyFrames;

    [Tooltip("One piece of chain.")]
    [SerializeField] private Sprite chainLink;

    [Header("Placement")]
    [Tooltip("The bridge reaches out to the left of the post instead of the right.")]
    [SerializeField] private bool extendsLeft;

    [Tooltip("The bridge starts down, ready to walk across.")]
    [SerializeField] private bool startLowered;

    [Header("Motion")]
    [Tooltip("Swing: the deck turns on its hinge, standing up when raised and coming down when lowered.\nDrop: the bridge never turns.")]
    [SerializeField] private Motion motion = Motion.Swing;

    [Tooltip("Swing only: the deck's angle when raised, in degrees.")]
    [SerializeField, Range(-180f, 180f)] private float raisedAngle = 90f;

    [Tooltip("Swing only: the deck's angle when lowered, in degrees.")]
    [SerializeField, Range(-180f, 180f)] private float loweredAngle = 0f;

    [Tooltip("Swing only: while it swings down, the deck also slides straight down until its top is level with the floor below it.")]
    [SerializeField] private bool slideToFloor;

    [Tooltip("Swing only: how far past its lowered angle the deck can keep swinging down, in degrees, looking for ground to rest on.")]
    [SerializeField, Range(-80f, 0f)] private float lowestAngle = -60f;

    [Tooltip("The furthest the bridge or the deck moves straight down looking for the floor, in units.")]
    [SerializeField, Min(0f)] private float maxDrop = 20f;

    [Tooltip("Seconds the bridge takes to come down.")]
    [SerializeField, Min(0.05f)] private float lowerTime = 1.3f;

    [Tooltip("Seconds the chain takes to winch the bridge back up.")]
    [SerializeField, Min(0.05f)] private float raiseTime = 2.4f;

    [Tooltip("Swing only: how far the deck bounces back up after slamming down, in degrees.")]
    [SerializeField, Min(0f)] private float bounceAngle = 3f;

    [Tooltip("Seconds the bounce after slamming down lasts.")]
    [SerializeField, Min(0.01f)] private float bounceTime = 0.22f;

    [Tooltip("How many pixels of chain pass over the pulley for it to turn one frame.")]
    [SerializeField, Min(0.5f)] private float pixelsPerPulleyFrame = 2f;

    [Header("Saving")]
    [Tooltip("Remember whether the bridge was left up or down, in the save file and between scenes.")]
    [SerializeField] private bool rememberState = true;

    [Tooltip("Name the bridge's state is saved under.")]
    [SerializeField] private string saveId = "";

    [Header("Sound")]
    [Tooltip("Mixer group the bridge's sounds play through.")]
    [SerializeField] private AudioMixerGroup output;

    [Tooltip("Looped while the deck moves.")]
    [SerializeField] private AudioClip chainLoop;

    [Tooltip("Volume of the chain loop.")]
    [SerializeField, Range(0f, 1f)] private float chainVolume = 0.5f;

    [Tooltip("Played when the deck slams down.")]
    [SerializeField] private AudioClip slamSound;

    [Tooltip("Volume of the slam.")]
    [SerializeField, Range(0f, 1f)] private float slamVolume = 1f;

    [Tooltip("Played when the deck reaches the top.")]
    [SerializeField] private AudioClip raisedSound;

    [Tooltip("Volume of the sound played at the top.")]
    [SerializeField, Range(0f, 1f)] private float raisedVolume = 0.6f;

    private const float PixelsPerUnit = 16f;
    private const float LoopFadeTime = 0.1f;
    private const float SweepStep = 1f;
    private const int SweepRefinements = 12;
    private const float ProbeSink = 1f / PixelsPerUnit;
    private const float ProbeThickness = 0.02f;
    private const float ProbeHingeGap = 16f / PixelsPerUnit;

    public bool IsLowered { get; private set; }
    public bool IsMoving => phase != Phase.Resting;

    private readonly List<SpriteRenderer> links = new List<SpriteRenderer>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    private ContactFilter2D solidFilter;
    private AudioSource loopSource;
    private AudioSource oneShotSource;
    private Phase phase;
    private Vector3 hingeLocal;
    private Vector3 bodyRest;
    private float angle;
    private float fromAngle;
    private float toAngle;
    private float drop;
    private float fromDrop;
    private float toDrop;
    private float timer;
    private float duration;
    private float linkLength;
    private float lastChainLength;
    private float pulleyTravel;
    private bool solidWhenClear;
    private bool chainDirty;
    private bool audioPaused;
    private bool fadingLoop;

#if UNITY_EDITOR
    private const string DefaultChainLoop = "Assets/Sound Effects/drawbridge_chain_loop.wav";
    private const string DefaultSlamSound = "Assets/Sound Effects/drawbridge_slam.wav";
    private const string DefaultRaisedSound = "Assets/Sound Effects/drawbridge_lever.wav";

    private void Reset()
    {
        output = VolumeSettings.SfxGroup;
        chainLoop = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultChainLoop);
        slamSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultSlamSound);
        raisedSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultRaisedSound);
    }

    private void OnValidate()
    {
        if (Application.isPlaying) return;
        ApplyFacing();
        if (deck != null) deck.localRotation = Quaternion.Euler(0f, 0f, StartAngle);
    }
#endif

    private float StartAngle => motion == Motion.Drop ? 0f : startLowered ? loweredAngle : raisedAngle;
    private Vector3 Hinge => Application.isPlaying ? hingeLocal : deck.localPosition;

    private string SaveKey => !string.IsNullOrEmpty(saveId) ? saveId : WorldState.SceneKey("drawbridge", this);
    private string LoweredKey => SaveKey + ":lowered";
    private string RaisedKey => SaveKey + ":raised";

    // The world state is restored before the scene loads, so the saved state is already known here.
    private void Awake()
    {
        if (rememberState)
        {
            if (WorldState.IsSet(LoweredKey)) startLowered = true;
            else if (WorldState.IsSet(RaisedKey)) startLowered = false;
        }

        ApplyFacing();
        IsLowered = startLowered;
        angle = StartAngle;
        if (deck != null) hingeLocal = deck.localPosition;
        if (body != null) bodyRest = body.position;

        AudioMixerGroup group = output != null ? output : VolumeSettings.SfxGroup;
        loopSource = CreateSource(group);
        oneShotSource = CreateSource(group);
        solidFilter = new ContactFilter2D { useTriggers = false };
        if (chainLink != null) linkLength = chainLink.rect.height / chainLink.pixelsPerUnit;

        ApplyPose();
        lastChainLength = ChainLength();
        chainDirty = true;
    }

    // Finding the floor needs the level's colliders, which aren't all registered yet during Awake.
    private void Start()
    {
        if (IsLowered)
        {
            if (motion == Motion.Drop)
            {
                drop = FloorDistance();
            }
            else
            {
                angle = RestingAngle();
                drop = slideToFloor ? SlideDistance(angle) : 0f;
            }
            ApplyPose();
            lastChainLength = ChainLength();
            chainDirty = true;
        }
        if (deckCollider != null) deckCollider.enabled = true;
    }

    private AudioSource CreateSource(AudioMixerGroup group)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = group;
        return source;
    }

    private void ApplyFacing()
    {
        if (body == null) return;
        Vector3 scale = body.localScale;
        scale.x = Mathf.Abs(scale.x) * (extendsLeft ? -1f : 1f);
        body.localScale = scale;
    }

    public void Lower() => MoveTo(true);
    public void Raise() => MoveTo(false);
    public void Toggle() => MoveTo(!IsLowered);

    private void MoveTo(bool lowered)
    {
        if (lowered == IsLowered) return;

        IsLowered = lowered;
        if (rememberState)
        {
            WorldState.Unset(lowered ? RaisedKey : LoweredKey);
            WorldState.Set(lowered ? LoweredKey : RaisedKey);
        }
        phase = Phase.Moving;
        fromAngle = angle;
        fromDrop = drop;
        float fullTime = lowered ? lowerTime : raiseTime;
        if (motion == Motion.Drop)
        {
            toAngle = angle;
            toDrop = lowered ? drop + FloorDistance() : 0f;
            duration = fullTime;
        }
        else
        {
            toAngle = lowered ? RestingAngle() : raisedAngle;
            toDrop = lowered && slideToFloor ? SlideDistance(toAngle) : 0f;
            float span = Mathf.Abs(raisedAngle - loweredAngle);
            duration = fullTime * (span > 0.01f ? Mathf.Clamp01(Mathf.Abs(toAngle - fromAngle) / span) : 1f);
        }
        duration = Mathf.Max(0.01f, duration);
        timer = 0f;
        solidWhenClear = false;

        if (deckCollider != null) deckCollider.enabled = false;
        PlayLoop();
    }

    private void Update()
    {
        PauseSoundWhileFrozen();
        FadeLoop(Time.deltaTime);

        if (phase == Phase.Moving) Move();
        else if (phase == Phase.Bouncing) Bounce();

        if (phase != Phase.Resting)
        {
            ApplyPose();
            chainDirty = true;
        }
        else if (solidWhenClear && IsClear())
        {
            solidWhenClear = false;
            if (deckCollider != null) deckCollider.enabled = true;
        }
    }

    private void LateUpdate()
    {
        if (!chainDirty) return;
        chainDirty = false;
        LayOutChain();
    }

    private void Move()
    {
        timer += Time.deltaTime;
        float t = Mathf.Clamp01(timer / duration);
        float eased = IsLowered ? t * t : t * t * (3f - 2f * t);
        angle = Mathf.LerpUnclamped(fromAngle, toAngle, eased);
        drop = Mathf.LerpUnclamped(fromDrop, toDrop, eased);
        if (t >= 1f) Arrive();
    }

    private void Bounce()
    {
        timer += Time.deltaTime;
        float t = Mathf.Clamp01(timer / bounceTime);
        angle = toAngle + bounceAngle * Mathf.Sin(t * Mathf.PI);
        if (t < 1f) return;

        angle = toAngle;
        Rest();
    }

    private void Arrive()
    {
        angle = toAngle;
        drop = toDrop;
        fadingLoop = true;

        if (IsLowered)
        {
            if (slamSound != null) oneShotSource.PlayOneShot(slamSound, slamVolume);
            if (bounceAngle > 0f && motion == Motion.Swing)
            {
                phase = Phase.Bouncing;
                timer = 0f;
                return;
            }
        }
        else if (raisedSound != null)
        {
            oneShotSource.PlayOneShot(raisedSound, raisedVolume);
        }

        Rest();
    }

    // The bridge is posed one last time here because Update skips resting bridges.
    private void Rest()
    {
        phase = Phase.Resting;
        ApplyPose();
        chainDirty = true;
        solidWhenClear = true;
    }

    private void ApplyPose()
    {
        if (deck != null)
        {
            deck.localRotation = Quaternion.Euler(0f, 0f, angle);
            deck.localPosition = hingeLocal;
            if (motion == Motion.Swing && drop != 0f) deck.position += Vector3.down * drop;
        }
        if (motion == Motion.Drop && body != null) body.position = bodyRest + Vector3.down * drop;
    }

    private Matrix4x4 DeckMatrix(float at)
    {
        Matrix4x4 parent = deck.parent != null ? deck.parent.localToWorldMatrix : Matrix4x4.identity;
        return parent * Matrix4x4.TRS(Hinge, Quaternion.Euler(0f, 0f, at), deck.localScale);
    }

    private static void WorldBox(Matrix4x4 m, Vector2 localCenter, Vector2 localSize, out Vector2 center, out Vector2 size, out float facing)
    {
        center = m.MultiplyPoint3x4(localCenter);
        Vector2 along = m.MultiplyVector(Vector3.right);
        Vector2 across = m.MultiplyVector(Vector3.up);
        size = new Vector2(localSize.x * along.magnitude, localSize.y * across.magnitude);
        facing = Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
    }

    // Drop: how far the deck can move straight down, as it is posed right now, before it hits the floor.
    private float FloorDistance()
    {
        if (deckCollider == null) return 0f;

        WorldBox(deckCollider.transform.localToWorldMatrix, deckCollider.offset, deckCollider.size, out Vector2 center, out Vector2 size, out float facing);
        int count = Physics2D.BoxCast(center, size, facing, Vector2.down, solidFilter, hits, maxDrop);
        float nearest = maxDrop;
        for (int i = 0; i < count; i++)
        {
            if (IsGround(hits[i].collider)) nearest = Mathf.Min(nearest, hits[i].distance);
        }
        return nearest;
    }

    // Slide To Floor: how far the deck, posed at the given angle on its hinge, has to slide straight down
    // for its top to be level with the floor beneath it. With no floor beneath it, it stays on the hinge.
    private float SlideDistance(float at)
    {
        if (deck == null || deckCollider == null) return 0f;

        Matrix4x4 m = DeckMatrix(at);
        Vector2 half = deckCollider.size / 2f;
        float top = float.MinValue, left = float.MaxValue, right = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            var corner = new Vector2(i % 2 == 0 ? -half.x : half.x, i < 2 ? -half.y : half.y);
            Vector2 point = m.MultiplyPoint3x4(deckCollider.offset + corner);
            top = Mathf.Max(top, point.y);
            left = Mathf.Min(left, point.x);
            right = Mathf.Max(right, point.x);
        }

        var probe = new Vector2(right - left, ProbeThickness);
        var center = new Vector2((left + right) / 2f, top - ProbeThickness / 2f);
        int count = Physics2D.BoxCast(center, probe, 0f, Vector2.down, solidFilter, hits, maxDrop);
        float nearest = -1f;
        for (int i = 0; i < count; i++)
        {
            if (IsGround(hits[i].collider) && (nearest < 0f || hits[i].distance < nearest)) nearest = hits[i].distance;
        }
        return nearest < 0f ? 0f : nearest + ProbeThickness;
    }

    // Sweeps the deck on from its lowered angle and returns the first angle where its top surface sits
    // just inside solid ground, so the hero can walk straight onto it.
    private float RestingAngle()
    {
        if (deck == null || deckCollider == null) return loweredAngle;

        float lowest = loweredAngle + lowestAngle;
        float clear = loweredAngle;
        for (float at = loweredAngle; at > lowest; at -= SweepStep)
        {
            if (TopTouchesGround(at)) return Refine(clear, at);
            clear = at;
        }
        return TopTouchesGround(lowest) ? Refine(clear, lowest) : lowest;
    }

    private float Refine(float clear, float touching)
    {
        if (clear == touching) return touching;
        for (int i = 0; i < SweepRefinements; i++)
        {
            float middle = (clear + touching) / 2f;
            if (TopTouchesGround(middle)) touching = middle;
            else clear = middle;
        }
        return touching;
    }

    // A thin strip just above the deck's top surface, leaving out the end at the hinge so the ledge
    // the bridge is mounted on doesn't count.
    private bool TopTouchesGround(float at)
    {
        Vector2 size = deckCollider.size;
        Vector2 offset = deckCollider.offset;
        float left = offset.x - size.x / 2f + ProbeHingeGap;
        float right = offset.x + size.x / 2f;
        float top = offset.y + size.y / 2f + ProbeSink;
        if (right <= left) return false;

        WorldBox(DeckMatrix(at), new Vector2((left + right) / 2f, top + ProbeThickness / 2f), new Vector2(right - left, ProbeThickness),
            out Vector2 center, out Vector2 probe, out float facing);
        int count = Physics2D.OverlapBox(center, probe, facing, solidFilter, overlaps);
        for (int i = 0; i < count; i++)
        {
            if (IsGround(overlaps[i])) return true;
        }
        return false;
    }

    private bool IsGround(Collider2D other)
    {
        if (other == deckCollider || other.transform.IsChildOf(transform)) return false;

        Rigidbody2D attached = other.attachedRigidbody;
        if (attached == null) return true;
        return attached.bodyType != RigidbodyType2D.Dynamic && !attached.TryGetComponent(out Enemy _);
    }

    // The deck only turns solid once nothing that moves is overlapping it, so it never closes up around the hero.
    private bool IsClear()
    {
        if (deckCollider == null) return true;

        WorldBox(deckCollider.transform.localToWorldMatrix, deckCollider.offset, deckCollider.size,
            out Vector2 center, out Vector2 size, out float facing);
        int count = Physics2D.OverlapBox(center, size, facing, solidFilter, overlaps);
        for (int i = 0; i < count; i++)
        {
            Rigidbody2D other = overlaps[i].attachedRigidbody;
            if (other != null && other.bodyType != RigidbodyType2D.Static) return false;
        }
        return true;
    }

    private float ChainLength()
    {
        if (chainEnd == null || pulley == null) return 0f;
        return Vector2.Distance(chainEnd.position, pulley.transform.position);
    }

    // Links hang off the root rather than the flipped body, so their world rotation isn't mirrored.
    private SpriteRenderer CreateLink()
    {
        var link = new GameObject("Chain Link").AddComponent<SpriteRenderer>();
        link.transform.SetParent(transform, false);
        link.sprite = chainLink;
        link.sortingLayerID = pulley.sortingLayerID;
        link.sortingOrder = pulley.sortingOrder - 1;
        return link;
    }

    // Links stay fixed to the deck end and disappear into the pulley, so the chain looks wound in rather than shrunk.
    private void LayOutChain()
    {
        if (linkLength <= 0f || chainEnd == null || pulley == null) return;

        Vector2 from = chainEnd.position;
        Vector2 to = pulley.transform.position;
        float length = Vector2.Distance(from, to);
        Vector2 direction = length > 0.0001f ? (to - from) / length : Vector2.up;
        Quaternion rotation = Quaternion.LookRotation(Vector3.forward, direction);

        int needed = Mathf.CeilToInt(length / linkLength);
        while (links.Count < needed) links.Add(CreateLink());

        for (int i = 0; i < links.Count; i++)
        {
            SpriteRenderer link = links[i];
            bool shown = i * linkLength < length;
            link.enabled = shown;
            if (shown) link.transform.SetPositionAndRotation(from + direction * (linkLength * (i + 0.5f)), rotation);
        }

        TurnPulley(length);
    }

    private void TurnPulley(float length)
    {
        pulleyTravel += length - lastChainLength;
        lastChainLength = length;
        if (pulleyFrames == null || pulleyFrames.Length == 0) return;

        int step = Mathf.FloorToInt(pulleyTravel * PixelsPerUnit / pixelsPerPulleyFrame);
        int frame = ((step % pulleyFrames.Length) + pulleyFrames.Length) % pulleyFrames.Length;
        pulley.sprite = pulleyFrames[frame];
    }

    private void PlayLoop()
    {
        fadingLoop = false;
        if (chainLoop == null) return;

        loopSource.clip = chainLoop;
        loopSource.loop = true;
        loopSource.volume = chainVolume;
        if (!loopSource.isPlaying) loopSource.Play();
    }

    private void FadeLoop(float dt)
    {
        if (!fadingLoop) return;

        loopSource.volume = Mathf.MoveTowards(loopSource.volume, 0f, chainVolume * dt / LoopFadeTime);
        if (loopSource.volume > 0f) return;

        loopSource.Stop();
        fadingLoop = false;
    }

    private void PauseSoundWhileFrozen()
    {
        bool frozen = Time.timeScale == 0f;
        if (frozen == audioPaused) return;

        audioPaused = frozen;
        if (frozen)
        {
            loopSource.Pause();
            oneShotSource.Pause();
        }
        else
        {
            loopSource.UnPause();
            oneShotSource.UnPause();
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (deck == null || deckCollider == null) return;

        if (!Application.isPlaying) solidFilter = new ContactFilter2D { useTriggers = false };

        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.8f);
        if (motion == Motion.Drop)
        {
            float fall = IsLowered && Application.isPlaying ? 0f : FloorDistance();
            DrawDeck(Matrix4x4.Translate(Vector3.down * fall) * deckCollider.transform.localToWorldMatrix);
        }
        else
        {
            float rest = RestingAngle();
            float slide = slideToFloor ? SlideDistance(rest) : 0f;
            DrawDeck(Matrix4x4.Translate(Vector3.down * slide) * DeckMatrix(rest));
            DrawDeck(DeckMatrix(raisedAngle));
        }
        Gizmos.matrix = Matrix4x4.identity;

        if (chainEnd != null && pulley != null)
        {
            Gizmos.color = new Color(0.6f, 0.6f, 0.7f, 0.8f);
            Gizmos.DrawLine(chainEnd.position, pulley.transform.position);
        }
    }

    private void DrawDeck(Matrix4x4 matrix)
    {
        Gizmos.matrix = matrix;
        Gizmos.DrawWireCube(deckCollider.offset, deckCollider.size);
    }
}
