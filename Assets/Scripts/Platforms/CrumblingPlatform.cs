using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// Works on solid and one-way platforms, and on a parent holding several tiles:
// every sprite and collider under this object shakes and breaks together.
[DisallowMultipleComponent]
public class CrumblingPlatform : MonoBehaviour
{
    private enum Phase
    {
        Solid,
        Shaking,
        Broken,
        Rebuilding,
    }

    [Header("Timing")]
    [Tooltip("Seconds the platform shakes after the hero steps on it before it breaks. Stepping off doesn't stop it.")]
    [SerializeField, Min(0f)] private float shakeTime = 0.8f;

    [Tooltip("Seconds after breaking before the platform comes back on its own. 0 means it only comes back when the hero leaves the room, which it always does.")]
    [SerializeField, Min(0f)] private float respawnTime = 4f;

    [Header("Shaking")]
    [Tooltip("How far the platform jitters while shaking, in pixels. X is left and right, Y is up and down.")]
    [SerializeField] private Vector2Int shakePixels = new Vector2Int(1, 0);

    [Tooltip("How many times per second the platform jitters to a new spot while shaking.")]
    [SerializeField, Min(1f)] private float shakeRate = 30f;

    [Header("Breaking")]
    [Tooltip("Size of the pieces the platform breaks into, in pixels.")]
    [SerializeField, Min(2)] private int pieceSize = 8;

    [Tooltip("Most pieces the platform breaks into. Big platforms use bigger pieces to stay under this.")]
    [SerializeField, Min(1)] private int maxPieces = 40;

    [Tooltip("Fastest sideways speed the pieces fly apart with, in units per second. Pieces near the ends fly out the most.")]
    [SerializeField, Min(0f)] private float pieceSpread = 2f;

    [Tooltip("Fastest upward speed the pieces pop up with, in units per second.")]
    [SerializeField, Min(0f)] private float pieceLift = 3f;

    [Tooltip("How strongly the pieces are pulled down, in units per second squared.")]
    [SerializeField, Min(0f)] private float pieceGravity = 40f;

    [Tooltip("Seconds the pieces last, including the fade out.")]
    [SerializeField, Min(0.05f)] private float pieceLifetime = 0.9f;

    [Tooltip("Seconds at the end of the pieces' lifetime spent fading out.")]
    [SerializeField, Min(0f)] private float pieceFadeTime = 0.4f;

    [Header("Rebuilding")]
    [Tooltip("Seconds each piece takes to fly back into place when the platform comes back.")]
    [SerializeField, Min(0.05f)] private float rebuildTime = 0.35f;

    [Tooltip("Seconds over which the pieces set off, so they arrive one after another instead of all at once.")]
    [SerializeField, Min(0f)] private float rebuildStagger = 0.3f;

    [Tooltip("How far out to the sides the pieces fly back from, in units. Pieces near the ends come from furthest out.")]
    [SerializeField, Min(0f)] private float rebuildSpread = 1f;

    [Tooltip("How far below the platform the pieces fly back from, in units. They never start below the floor underneath.")]
    [SerializeField, Min(0f)] private float rebuildDrop = 1.5f;

    [Header("Sound")]
    [Tooltip("Mixer group the platform's sounds play through, so the SFX volume setting controls them. Left empty, the SFX group is used.")]
    [SerializeField] private AudioMixerGroup output;

    [Tooltip("Looped while the platform shakes, and while its pieces fly back together. The rebuild is only heard if the hero is in the platform's room.")]
    [SerializeField] private AudioClip shakeSound;

    [Tooltip("Volume of the shaking loop.")]
    [SerializeField, Range(0f, 1f)] private float shakeVolume = 0.7f;

    [Tooltip("Played when the platform breaks. One is picked at random.")]
    [SerializeField] private AudioClip[] breakSounds;

    [Tooltip("Volume of the breaking sound.")]
    [SerializeField, Range(0f, 1f)] private float breakVolume = 1f;

    private const float PixelsPerUnit = 16f;
    private const float StandTolerance = 0.25f;

    private class Visual
    {
        public SpriteRenderer source;
        public SpriteRenderer copy;
    }

    private class PieceTemplate
    {
        public Visual visual;
        public Sprite sprite;
        public bool ownsSprite;
        public Vector2 localCenter;
    }

    private class Piece
    {
        public SpriteRenderer renderer;
        public Color color;
        public Vector2 velocity;
        public float age;
        public bool landed;
    }

    private class RebuildPiece
    {
        public SpriteRenderer renderer;
        public Color color;
        public Vector3 from;
        public Vector3 home;
        public float delay;
    }

    private readonly List<Collider2D> colliders = new List<Collider2D>();
    private readonly List<RebuildPiece> rebuilding = new List<RebuildPiece>();
    private readonly List<Visual> visuals = new List<Visual>();
    private readonly List<PieceTemplate> templates = new List<PieceTemplate>();
    private readonly List<Piece> pieces = new List<Piece>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly List<RaycastHit2D> rayHits = new List<RaycastHit2D>();

    private ContactFilter2D solidFilter;
    private HeroController hero;
    private Room room;
    private AudioSource audioSource;
    private Phase phase;
    private float timer;
    private float nextShakeTime;
    private Vector2Int shakeOffset;
    private Bounds area;
    private bool returnRequested;
    private bool audioPaused;
    private bool fadingLoop;

    private const float LoopFadeTime = 0.08f;

#if UNITY_EDITOR
    private const string DefaultShakeSound = "Assets/Sound Effects/crumble_shake_loop.wav";
    private const string DefaultBreakSound = "Assets/Sound Effects/crumble_break.wav";

    private void Reset()
    {
        output = VolumeSettings.SfxGroup;
        shakeSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultShakeSound);
        breakSounds = LoadDefault(DefaultBreakSound);
    }

    private static AudioClip[] LoadDefault(string path)
    {
        var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        return clip != null ? new[] { clip } : new AudioClip[0];
    }
#endif

    private void Awake()
    {
        foreach (Collider2D part in GetComponentsInChildren<Collider2D>())
        {
            if (!part.isTrigger && part.enabled) colliders.Add(part);
        }

        foreach (SpriteRenderer source in GetComponentsInChildren<SpriteRenderer>())
        {
            if (!source.enabled) continue;

            var copy = new GameObject(source.name + " (Crumbling)").AddComponent<SpriteRenderer>();
            copy.transform.SetParent(source.transform, false);
            copy.enabled = false;
            visuals.Add(new Visual { source = source, copy = copy });
        }

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.outputAudioMixerGroup = output != null ? output : VolumeSettings.SfxGroup;

        solidFilter = new ContactFilter2D { useTriggers = false };
    }

    private void Start()
    {
        hero = FindFirstObjectByType<HeroController>();
        room = FindRoom();
    }

    private void OnEnable()
    {
        Room.Left += OnRoomLeft;
    }

    private void OnDisable()
    {
        Room.Left -= OnRoomLeft;
        ResetPlatform();
    }

    private void OnDestroy()
    {
        foreach (Piece piece in pieces)
        {
            if (piece.renderer != null) Destroy(piece.renderer.gameObject);
        }
        foreach (RebuildPiece piece in rebuilding)
        {
            if (piece.renderer != null) Destroy(piece.renderer.gameObject);
        }
        foreach (PieceTemplate template in templates)
        {
            if (template.ownsSprite) Destroy(template.sprite);
        }
    }

    private Room FindRoom()
    {
        Room parent = GetComponentInParent<Room>();
        if (parent != null) return parent;

        Vector2 center = colliders.Count > 0 ? (Vector2)colliders[0].bounds.center : (Vector2)transform.position;
        foreach (Room candidate in FindObjectsByType<Room>(FindObjectsSortMode.None))
        {
            if (candidate.CameraBounds != null && candidate.CameraBounds.OverlapPoint(center)) return candidate;
        }
        return null;
    }

    private void OnRoomLeft(Room left)
    {
        if (room == null || left == room) ResetPlatform();
    }

    // Brings the platform back so it's whole when the hero returns. A broken platform waits until
    // nothing is standing in its space, so it never closes up around the hero.
    public void ResetPlatform()
    {
        if (phase == Phase.Shaking)
        {
            if (audioSource != null) audioSource.Stop();
            ShowOriginals();
            phase = Phase.Solid;
        }
        else if (phase == Phase.Broken)
        {
            returnRequested = true;
        }
    }

    private void FixedUpdate()
    {
        if (phase == Phase.Solid && HeroIsStanding()) StartShaking();
    }

    private bool HeroIsStanding()
    {
        if (hero == null) hero = FindFirstObjectByType<HeroController>();
        if (hero == null) return false;

        float feet = hero.transform.position.y;
        foreach (Collider2D part in colliders)
        {
            if (part != null && part.enabled && hero.IsStandingOn(part) && feet >= part.bounds.max.y - StandTolerance)
                return true;
        }
        return false;
    }

    private void Update()
    {
        PauseSoundWhileFrozen();

        float dt = Time.deltaTime;
        UpdatePieces(dt);

        switch (phase)
        {
            case Phase.Shaking:
                timer += dt;
                if (timer >= shakeTime) Break();
                else Shake();
                break;

            case Phase.Broken:
                timer += dt;
                bool due = returnRequested || (respawnTime > 0f && timer >= respawnTime);
                if (due && IsClear()) StartRebuilding();
                break;

            case Phase.Rebuilding:
                timer += dt;
                bool piecesHome = MoveRebuildPieces();
                if (piecesHome) fadingLoop = true;
                if (piecesHome && IsClear()) FinishRebuilding();
                break;
        }

        FadeLoop(dt);
    }

    private void FadeLoop(float dt)
    {
        if (!fadingLoop) return;

        audioSource.volume = Mathf.MoveTowards(audioSource.volume, 0f, shakeVolume * dt / LoopFadeTime);
        if (audioSource.volume > 0f) return;

        audioSource.Stop();
        fadingLoop = false;
    }

    private void PlayLoop()
    {
        fadingLoop = false;
        if (shakeSound == null) return;

        audioSource.clip = shakeSound;
        audioSource.loop = true;
        audioSource.volume = shakeVolume;
        audioSource.Play();
    }

    private void PauseSoundWhileFrozen()
    {
        bool frozen = Time.timeScale == 0f;
        if (frozen == audioPaused) return;

        audioPaused = frozen;
        if (frozen) audioSource.Pause();
        else audioSource.UnPause();
    }

    private void StartShaking()
    {
        phase = Phase.Shaking;
        timer = 0f;
        nextShakeTime = 0f;
        shakeOffset = Vector2Int.zero;
        ShowCopies();
        PlayLoop();
    }

    private void Shake()
    {
        if (timer < nextShakeTime) return;

        nextShakeTime = timer + 1f / shakeRate;
        shakeOffset = new Vector2Int(Jitter(shakePixels.x, shakeOffset.x), Jitter(shakePixels.y, shakeOffset.y));
        MoveCopies((Vector2)shakeOffset / PixelsPerUnit);
    }

    // A random whole-pixel offset that's never the same as the last one, so every jitter is visible.
    private static int Jitter(int range, int previous)
    {
        range = Mathf.Abs(range);
        if (range == 0) return 0;

        int next = Random.Range(-range, range);
        return next >= previous ? next + 1 : next;
    }

    private void Break()
    {
        phase = Phase.Broken;
        timer = 0f;
        area = Area();

        SpawnPieces();
        foreach (Collider2D part in colliders)
        {
            if (part != null) part.enabled = false;
        }
        foreach (Visual visual in visuals)
        {
            visual.copy.enabled = false;
            visual.source.enabled = false;
        }

        audioSource.Stop();
        audioSource.loop = false;
        audioSource.volume = 1f;
        if (breakSounds == null || breakSounds.Length == 0) return;
        AudioClip clip = breakSounds[Random.Range(0, breakSounds.Length)];
        if (clip != null) audioSource.PlayOneShot(clip, breakVolume);
    }

    // The pieces fly back the way they fell: in from below and the sides, slowing as they reach their spot.
    // The platform turns solid only once every piece is home.
    private void StartRebuilding()
    {
        phase = Phase.Rebuilding;
        timer = 0f;
        returnRequested = false;
        shakeOffset = Vector2Int.zero;
        if (templates.Count == 0) BuildTemplates();

        Vector2 center = area.center;
        float halfWidth = Mathf.Max(area.extents.x, 0.01f);
        foreach (PieceTemplate template in templates)
        {
            SpriteRenderer renderer = CreatePiece(template, Vector3.zero);
            Vector3 home = renderer.transform.position;

            float drop = rebuildDrop * Random.Range(0.5f, 1f);
            if (Lands(renderer.bounds, drop, out float floor)) drop = floor;
            float side = Mathf.Clamp((home.x - center.x) / halfWidth, -1f, 1f);
            Vector3 from = home + new Vector3(side * rebuildSpread * Random.Range(0.5f, 1f), -drop, 0f);

            var piece = new RebuildPiece
            {
                renderer = renderer,
                color = renderer.color,
                from = from,
                home = home,
                delay = Random.Range(0f, rebuildStagger),
            };
            rebuilding.Add(piece);
        }
        MoveRebuildPieces();

        if (room == null || Room.Current == room) PlayLoop();
    }

    private bool MoveRebuildPieces()
    {
        bool done = true;
        foreach (RebuildPiece piece in rebuilding)
        {
            if (piece.renderer == null) continue;

            float t = Mathf.Clamp01((timer - piece.delay) / rebuildTime);
            if (t < 1f) done = false;

            float eased = 1f - (1f - t) * (1f - t);
            piece.renderer.transform.position = Vector3.LerpUnclamped(piece.from, piece.home, eased);
            Color color = piece.color;
            color.a *= Mathf.Clamp01(t * 3f);
            piece.renderer.color = color;
        }
        return done;
    }

    private void FinishRebuilding()
    {
        foreach (RebuildPiece piece in rebuilding)
        {
            if (piece.renderer != null) Destroy(piece.renderer.gameObject);
        }
        rebuilding.Clear();

        foreach (Collider2D part in colliders)
        {
            if (part != null) part.enabled = true;
        }
        ShowOriginals();
        phase = Phase.Solid;
    }

    private Bounds Area()
    {
        bool found = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        foreach (Collider2D part in colliders)
        {
            if (part == null) continue;
            if (found) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            found = true;
        }
        foreach (Visual visual in visuals)
        {
            if (found) break;
            bounds = visual.source.bounds;
            found = true;
        }
        return bounds;
    }

    private bool IsClear()
    {
        int count = Physics2D.OverlapBox(area.center, area.size, 0f, solidFilter, overlaps);
        for (int i = 0; i < count; i++)
        {
            Rigidbody2D body = overlaps[i].attachedRigidbody;
            if (body != null && body.bodyType != RigidbodyType2D.Static) return false;
        }
        return true;
    }

    // The originals stay put with their colliders; copies are shaken and faded instead, so the hero
    // standing on the platform is never jostled by it.
    private void ShowCopies()
    {
        foreach (Visual visual in visuals)
        {
            if (visual.source == null || visual.copy == null) continue;

            CopyLook(visual.source, visual.copy);
            visual.copy.transform.position = visual.source.transform.position + (Vector3)((Vector2)shakeOffset / PixelsPerUnit);
            visual.copy.enabled = true;
            visual.source.enabled = false;
        }
    }

    private void ShowOriginals()
    {
        foreach (Visual visual in visuals)
        {
            if (visual.copy != null) visual.copy.enabled = false;
            if (visual.source != null) visual.source.enabled = true;
        }
    }

    private void MoveCopies(Vector2 offset)
    {
        foreach (Visual visual in visuals)
        {
            if (visual.source == null || visual.copy == null) continue;
            visual.copy.transform.position = visual.source.transform.position + (Vector3)offset;
        }
    }

    private static void CopyLook(SpriteRenderer from, SpriteRenderer to)
    {
        to.gameObject.layer = from.gameObject.layer;
        to.sprite = from.sprite;
        to.color = from.color;
        to.flipX = from.flipX;
        to.flipY = from.flipY;
        to.drawMode = from.drawMode;
        if (from.drawMode != SpriteDrawMode.Simple)
        {
            to.size = from.size;
            to.tileMode = from.tileMode;
            to.adaptiveModeThreshold = from.adaptiveModeThreshold;
        }
        to.sharedMaterial = from.sharedMaterial;
        to.sortingLayerID = from.sortingLayerID;
        to.sortingOrder = from.sortingOrder;
        to.maskInteraction = from.maskInteraction;
        to.spriteSortPoint = from.spriteSortPoint;
        to.renderingLayerMask = from.renderingLayerMask;
    }

    private void SpawnPieces()
    {
        if (templates.Count == 0) BuildTemplates();

        Vector2 center = area.center;
        float halfWidth = Mathf.Max(area.extents.x, 0.01f);
        Vector3 offset = (Vector2)shakeOffset / PixelsPerUnit;

        foreach (PieceTemplate template in templates)
        {
            SpriteRenderer renderer = CreatePiece(template, offset);
            Vector3 position = renderer.transform.position;

            float side = Mathf.Clamp((position.x - center.x) / halfWidth, -1f, 1f);
            pieces.Add(new Piece
            {
                renderer = renderer,
                color = renderer.color,
                velocity = new Vector2(side * pieceSpread * Random.Range(0.5f, 1f), Random.Range(0f, pieceLift)),
            });
        }
    }

    private static SpriteRenderer CreatePiece(PieceTemplate template, Vector3 offset)
    {
        Transform from = template.visual.source.transform;
        var renderer = new GameObject("Platform Piece").AddComponent<SpriteRenderer>();
        CopyLook(template.visual.source, renderer);
        renderer.sprite = template.sprite;
        renderer.transform.SetPositionAndRotation(from.TransformPoint(template.localCenter) + offset, from.rotation);
        renderer.transform.localScale = from.lossyScale;
        return renderer;
    }

    // Cuts each sprite into a grid of pieces that use the same texture, so no pixels need to be read.
    // Sprites that can't be cut (sliced, tiled or tightly packed) fall as one piece.
    private void BuildTemplates()
    {
        int size = PieceSize();
        foreach (Visual visual in visuals)
        {
            Sprite sprite = visual.source.sprite;
            if (sprite == null) continue;

            if (!CanCut(visual.source))
            {
                templates.Add(new PieceTemplate { visual = visual, sprite = sprite });
                continue;
            }

            Rect rect = sprite.textureRect;
            Vector2 rectOffset = sprite.textureRectOffset;
            for (float y = 0f; y < rect.height; y += size)
            {
                for (float x = 0f; x < rect.width; x += size)
                {
                    float width = Mathf.Min(size, rect.width - x);
                    float height = Mathf.Min(size, rect.height - y);
                    Sprite piece = Sprite.Create(sprite.texture, new Rect(rect.x + x, rect.y + y, width, height),
                        new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    piece.name = sprite.name + " Piece";

                    Vector2 local = (rectOffset + new Vector2(x + width / 2f, y + height / 2f) - sprite.pivot) / sprite.pixelsPerUnit;
                    if (visual.source.flipX) local.x = -local.x;
                    if (visual.source.flipY) local.y = -local.y;

                    templates.Add(new PieceTemplate { visual = visual, sprite = piece, ownsSprite = true, localCenter = local });
                }
            }
        }
    }

    private static bool CanCut(SpriteRenderer renderer)
    {
        Sprite sprite = renderer.sprite;
        return renderer.drawMode == SpriteDrawMode.Simple
            && sprite.texture != null
            && !(sprite.packed && sprite.packingMode == SpritePackingMode.Tight);
    }

    private int PieceSize()
    {
        int largest = 1;
        foreach (Visual visual in visuals)
        {
            if (visual.source.sprite == null || !CanCut(visual.source)) continue;
            Rect rect = visual.source.sprite.textureRect;
            largest = Mathf.Max(largest, Mathf.CeilToInt(Mathf.Max(rect.width, rect.height)));
        }

        int size = Mathf.Max(2, pieceSize);
        while (size < largest && CountPieces(size) > maxPieces) size++;
        return size;
    }

    private int CountPieces(int size)
    {
        int count = 0;
        foreach (Visual visual in visuals)
        {
            if (visual.source.sprite == null) continue;
            if (!CanCut(visual.source))
            {
                count++;
                continue;
            }

            Rect rect = visual.source.sprite.textureRect;
            count += Mathf.CeilToInt(rect.width / size) * Mathf.CeilToInt(rect.height / size);
        }
        return count;
    }

    private void UpdatePieces(float dt)
    {
        float fadeStart = pieceLifetime - pieceFadeTime;
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            Piece piece = pieces[i];
            piece.age += dt;
            if (piece.renderer == null || piece.age >= pieceLifetime)
            {
                if (piece.renderer != null) Destroy(piece.renderer.gameObject);
                pieces.RemoveAt(i);
                continue;
            }

            if (!piece.landed)
            {
                piece.velocity.y -= pieceGravity * dt;
                Vector2 move = piece.velocity * dt;
                if (move.y < 0f && Lands(piece.renderer.bounds, -move.y, out float drop))
                {
                    move.y = -drop;
                    piece.landed = true;
                }
                piece.renderer.transform.position += (Vector3)move;
            }

            float alpha = piece.age <= fadeStart || pieceFadeTime <= 0f ? 1f : 1f - (piece.age - fadeStart) / pieceFadeTime;
            Color color = piece.color;
            color.a *= Mathf.Clamp01(alpha);
            piece.renderer.color = color;
        }
    }

    // Pieces settle on level geometry below them instead of falling through the floor.
    private bool Lands(Bounds bounds, float distance, out float drop)
    {
        drop = distance;
        var origin = new Vector2(bounds.center.x, bounds.min.y);
        int count = Physics2D.Raycast(origin, Vector2.down, solidFilter, rayHits, distance);

        bool landed = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = rayHits[i];
            if (hit.distance <= 0f) continue;
            if (hit.rigidbody != null && hit.rigidbody.bodyType != RigidbodyType2D.Static) continue;
            if (hit.distance < drop)
            {
                drop = hit.distance;
                landed = true;
            }
        }
        return landed;
    }
}
