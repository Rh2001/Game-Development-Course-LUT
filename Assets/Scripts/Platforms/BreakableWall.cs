using System.Collections.Generic;
using UnityEngine;

// A wall that breaks open after a set number of the hero's hits, like the hidden walls in Symphony of the Night.
// Every hit counts as one, however much damage it does. Each hit cracks the stone further, sparks where the
// blow lands and shakes the wall; the last one shatters every sprite under this object and switches off its
// colliders. Being broken is saved with the world state, so the wall stays open.
//
// Put the wall's sprites (any number of tiles) and solid colliders on this object or its children. A trigger
// collider under it is a hit area only: blows landing there count, but nothing stands on it, e.g. a strip just
// above a breakable floor so a low swing can reach it.
[DisallowMultipleComponent]
public class BreakableWall : MonoBehaviour, IDamageableAt
{
    [Header("Breaking")]
    [Tooltip("Hits it takes to break the wall open.")]
    [SerializeField, Min(1)] private int hitsToBreak = 4;

    [Tooltip("Only the hero's crouching attack counts.")]
    [SerializeField] private bool crouchAttacksOnly;

    public bool CrouchAttacksOnly => crouchAttacksOnly;

    [Header("Sound")]
    [Tooltip("Played on every hit that doesn't break the wall.")]
    [SerializeField] private AudioClip[] hitSounds;

    [Tooltip("Volume of the hit sound.")]
    [SerializeField, Range(0f, 1f)] private float hitVolume = 1f;

    [Tooltip("Played when the wall breaks open.")]
    [SerializeField] private AudioClip[] breakSounds;

    [Tooltip("Volume of the breaking sound.")]
    [SerializeField, Range(0f, 1f)] private float breakVolume = 1f;

    [Tooltip("How much the pitch of the hit sound varies.")]
    [SerializeField, Range(0f, 0.5f)] private float pitchVariation = 0.08f;

    [Header("Cracks")]
    [Tooltip("Colour of the cracks.")]
    [SerializeField] private Color crackColor = new Color32(24, 12, 34, 255);

    [Tooltip("Colour of the thin lit edge under each crack.")]
    [SerializeField] private Color crackEdgeColor = new Color32(140, 110, 175, 200);

    [Tooltip("How long the cracks grow on each hit, as a share of the wall's height.")]
    [SerializeField, Range(0.05f, 1f)] private float crackLength = 0.3f;

    [Header("Shaking")]
    [Tooltip("How far the wall jolts sideways when hit, in units.")]
    [SerializeField, Min(0f)] private float shakeDistance = 0.06f;

    [Tooltip("Seconds the wall shakes after each hit.")]
    [SerializeField, Min(0f)] private float shakeTime = 0.15f;

    [Header("Shattering")]
    [Tooltip("Pieces each sprite breaks into, across and down.")]
    [SerializeField] private Vector2Int shards = new Vector2Int(2, 2);

    [Tooltip("How hard the pieces burst outward.")]
    [SerializeField, Min(0f)] private float shatterForce = 5f;

    [Tooltip("Seconds the pieces last before they've faded away.")]
    [SerializeField, Min(0.1f)] private float shardLifetime = 1.1f;

    [Tooltip("How strongly the pieces fall.")]
    [SerializeField, Min(0f)] private float shardGravity = 14f;

    [Header("Save")]
    [Tooltip("Remember that the wall was broken.")]
    [SerializeField] private bool stayBroken = true;

    [Tooltip("Name the broken wall is saved under.")]
    [SerializeField] private string saveId = "";

    private readonly List<SpriteRenderer> tiles = new List<SpriteRenderer>();
    private readonly List<Collider2D> solids = new List<Collider2D>();
    private readonly Dictionary<Transform, Vector3> homes = new Dictionary<Transform, Vector3>();

    private SpriteRenderer crackRenderer;
    private Texture2D crackTexture;
    private Sprite crackSprite;
    private Bounds area;
    private float pixelsPerUnit = 16f;
    private AudioSource audioSource;
    private int hits;
    private bool broken;
    private float shakeTimer;

    public bool IsBroken => broken;
    private string SaveKey => !string.IsNullOrEmpty(saveId) ? saveId : WorldState.SceneKey("wall", this);

#if UNITY_EDITOR
    private void Reset()
    {
        hitSounds = LoadDefault("Assets/Sound Effects/hit_enemy.wav");
        breakSounds = LoadDefault("Assets/Sound Effects/crumble_break.wav");
    }

    private static AudioClip[] LoadDefault(string path)
    {
        var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        return clip != null ? new[] { clip } : new AudioClip[0];
    }
#endif

    private void Awake()
    {
        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>())
        {
            if (!part.enabled || part.sprite == null) continue;
            tiles.Add(part);
            homes[part.transform] = part.transform.localPosition;
        }
        foreach (Collider2D part in GetComponentsInChildren<Collider2D>())
        {
            if (!part.isTrigger && part.enabled) solids.Add(part);
        }

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;

        BuildCrackLayer();
    }

    private void Start()
    {
        if (stayBroken && WorldState.IsSet(SaveKey)) SetBroken();
    }

    private void OnDestroy()
    {
        if (crackSprite != null) Destroy(crackSprite);
        if (crackTexture != null) Destroy(crackTexture);
    }

    public void TakeDamage(int amount, Vector2 sourcePosition) =>
        TakeDamage(amount, sourcePosition, ClosestPoint(sourcePosition + Vector2.up * 1.3f));

    // The damage is ignored on purpose: every hit counts as one.
    public void TakeDamage(int amount, Vector2 sourcePosition, Vector2 impactPoint)
    {
        if (broken) return;

        // Any other blow does nothing at all, not even a spark, so the wall passes for ordinary stone.
        if (crouchAttacksOnly && !HeroCrouchAttacking()) return;

        hits++;
        bool last = hits >= hitsToBreak;
        HitEffects.PlaySpark(impactPoint, last);

        if (last)
        {
            Break();
            return;
        }

        AddCracks(impactPoint, hits);
        shakeTimer = shakeTime;
        PlayOne(hitSounds, hitVolume, true);
    }

    private void Update()
    {
        if (shakeTimer <= 0f) return;

        shakeTimer -= Time.deltaTime;
        float side = shakeTimer > 0f ? (Mathf.Repeat(shakeTimer * 60f, 2f) < 1f ? 1f : -1f) * shakeDistance * (shakeTimer / shakeTime) : 0f;
        foreach (KeyValuePair<Transform, Vector3> home in homes)
        {
            if (home.Key != null) home.Key.localPosition = home.Value + new Vector3(side, 0f, 0f);
        }
        if (crackRenderer != null) crackRenderer.transform.position = area.center + new Vector3(side, 0f, 0f);
    }

    private void Break()
    {
        foreach (KeyValuePair<Transform, Vector3> home in homes)
        {
            if (home.Key != null) home.Key.localPosition = home.Value;
        }
        foreach (SpriteRenderer tile in tiles)
        {
            if (tile != null && tile.enabled)
                SpriteShatter.Spawn(tile, Mathf.Max(1, shards.x), Mathf.Max(1, shards.y), shatterForce, shardLifetime, shardGravity, tile.color);
        }

        SetBroken();
        if (stayBroken) WorldState.Set(SaveKey);
        PlayOne(breakSounds, breakVolume, false);
    }

    private void SetBroken()
    {
        broken = true;
        shakeTimer = 0f;
        foreach (SpriteRenderer tile in tiles)
        {
            if (tile != null) tile.enabled = false;
        }
        foreach (Collider2D solid in solids)
        {
            if (solid != null) solid.enabled = false;
        }
        if (crackRenderer != null) crackRenderer.enabled = false;
    }

    private HeroController hero;

    private bool HeroCrouchAttacking()
    {
        if (hero == null) hero = FindFirstObjectByType<HeroController>();
        return hero != null && hero.IsCrouchAttacking;
    }

    private Vector2 ClosestPoint(Vector2 point)
    {
        foreach (Collider2D solid in solids)
        {
            if (solid != null && solid.enabled) return solid.ClosestPoint(point);
        }
        return area.ClosestPoint(point);
    }

    // ---------- Cracks ----------

    // A see-through texture laid over the whole wall, at the same pixel size as its art, that cracks get drawn into.
    private void BuildCrackLayer()
    {
        if (tiles.Count == 0) return;

        area = tiles[0].bounds;
        int order = tiles[0].sortingOrder;
        foreach (SpriteRenderer tile in tiles)
        {
            area.Encapsulate(tile.bounds);
            order = Mathf.Max(order, tile.sortingOrder);
        }

        Sprite first = tiles[0].sprite;
        float scale = Mathf.Abs(tiles[0].transform.lossyScale.x);
        pixelsPerUnit = first.pixelsPerUnit / Mathf.Max(scale, 0.0001f);

        int width = Mathf.Max(1, Mathf.CeilToInt(area.size.x * pixelsPerUnit));
        int height = Mathf.Max(1, Mathf.CeilToInt(area.size.y * pixelsPerUnit));
        crackTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = name + " Cracks",
        };
        crackTexture.SetPixels32(new Color32[width * height]);
        crackTexture.Apply();

        crackSprite = Sprite.Create(crackTexture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
        crackRenderer = new GameObject("Cracks").AddComponent<SpriteRenderer>();
        crackRenderer.transform.SetParent(transform, true);
        crackRenderer.transform.position = area.center;
        crackRenderer.sprite = crackSprite;
        crackRenderer.sharedMaterial = tiles[0].sharedMaterial;
        crackRenderer.sortingLayerID = tiles[0].sortingLayerID;
        crackRenderer.sortingOrder = order + 1;
    }

    // More and longer cracks with each hit, starting where the blow landed.
    private void AddCracks(Vector2 impactPoint, int hit)
    {
        if (crackTexture == null) return;

        Vector2 start = (impactPoint - (Vector2)area.min) * pixelsPerUnit;
        start.x = Mathf.Clamp(start.x, 1f, crackTexture.width - 2f);
        start.y = Mathf.Clamp(start.y, 1f, crackTexture.height - 2f);

        int length = Mathf.Max(4, Mathf.RoundToInt(crackTexture.height * crackLength * (0.6f + 0.25f * hit)));
        int count = 1 + hit;
        // Blows land on the wall's face, so the cracks fan out into the stone rather than off its edge.
        Vector2 inward = new Vector2(crackTexture.width, crackTexture.height) * 0.5f - start;
        float baseAngle = inward.sqrMagnitude > 1f ? Mathf.Atan2(inward.y, inward.x) : Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < count; i++)
        {
            float spread = count > 1 ? Mathf.Lerp(-1.5f, 1.5f, i / (count - 1f)) : 0f;
            DrawCrack(start, baseAngle + spread + Random.Range(-0.3f, 0.3f), length, 0);
        }
        crackTexture.Apply();
    }

    private void DrawCrack(Vector2 position, float angle, int length, int depth)
    {
        float heading = angle;
        for (int step = 0; step < length; step++)
        {
            heading += Random.Range(-0.5f, 0.5f);
            heading = Mathf.Lerp(heading, angle, 0.25f);   // wanders, but keeps its general direction
            position += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));

            int x = Mathf.RoundToInt(position.x), y = Mathf.RoundToInt(position.y);
            if (x < 0 || y < 0 || x >= crackTexture.width || y >= crackTexture.height) return;

            Plot(x + 1, y - 1, crackEdgeColor, false);
            Plot(x, y, crackColor, true);
            if (depth == 0 && step < length / 3) Plot(x + 1, y, crackColor, true);  // wider near where the blow landed

            if (depth < 2 && Random.value < 0.07f)
                DrawCrack(position, heading + (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.6f, 1.1f), Mathf.RoundToInt((length - step) * 0.6f), depth + 1);
        }
    }

    private void Plot(int x, int y, Color color, bool overwrite)
    {
        if (x < 0 || y < 0 || x >= crackTexture.width || y >= crackTexture.height) return;
        if (!overwrite && crackTexture.GetPixel(x, y).a > 0.9f) return;   // never paint the edge over a crack
        crackTexture.SetPixel(x, y, color);
    }

    private void PlayOne(AudioClip[] clips, float volume, bool vary)
    {
        AudioClip clip = Sfx.Pick(clips);
        if (clip == null) return;

        audioSource.pitch = vary ? 1f + Random.Range(-pitchVariation, pitchVariation) : 1f;
        audioSource.PlayOneShot(clip, volume);
    }
}
