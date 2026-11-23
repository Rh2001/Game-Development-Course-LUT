using UnityEngine;

public class AfterimageTrail : MonoBehaviour
{
    [Header("Ghosts")]
    [Tooltip("How many ghost copies follow the character. More ghosts make a longer trail.")]
    [SerializeField, Range(1, 12)] private int ghostCount = 5;

    [Tooltip("Seconds between each ghost. Each ghost shows where the character was this much earlier than the one in front of it. Higher values stretch the trail out.")]
    [SerializeField] private float ghostSpacing = 0.04f;

    [Tooltip("Colour the ghosts are tinted. Alpha is ignored; use Start Alpha instead.")]
    [SerializeField] private Color tint = new Color(0.55f, 0.35f, 1f, 1f);

    [Tooltip("Opacity of the ghost closest to the character. Ghosts further back fade out evenly from this value.")]
    [SerializeField, Range(0f, 1f)] private float startAlpha = 0.6f;

    [Tooltip("Optional material for the ghosts, for example an additive material for a glow. Leave empty to use the character's own material.")]
    [SerializeField] private Material ghostMaterial;

    [Header("Trigger")]
    [Tooltip("Show the trail when the character starts moving from a standstill.")]
    [SerializeField] private bool triggerOnMove = true;

    [Tooltip("Show the trail when the character turns to face the other way.")]
    [SerializeField] private bool triggerOnTurn = true;

    [Tooltip("Show the trail when the character leaves the ground going up.")]
    [SerializeField] private bool triggerOnJump = true;

    [Tooltip("Show the trail once the character has been falling for at least Min Fall Distance. It stays on for the rest of the fall.")]
    [SerializeField] private bool triggerOnFall = true;

    [Tooltip("Keep the trail on for as long as the character runs at top speed during one of the Top Speed States, e.g. the water priestess surfing.")]
    [SerializeField] private bool triggerOnTopSpeed;

    [Tooltip("How close to the character's top running speed counts as top speed. 0.95 means 95% of it.")]
    [SerializeField, Range(0.5f, 1f)] private float topSpeedFraction = 0.95f;

    [Tooltip("Animator states in which top speed shows the trail. Leave empty for any state.")]
    [SerializeField] private string[] topSpeedStates = { "Surf" };

    [Tooltip("Seconds the trail stays fully visible after a trigger. Triggering again restarts this timer.")]
    [SerializeField] private float activeTime = 0.35f;

    [Tooltip("Seconds the trail takes to fade away after Active Time runs out.")]
    [SerializeField] private float fadeTime = 0.2f;

    [Tooltip("Horizontal speed (units per second) that counts as moving, for the Move trigger.")]
    [SerializeField] private float moveThreshold = 0.5f;

    [Tooltip("Vertical speed (units per second) that counts as rising or falling, for the Jump and Fall triggers. Raise it to ignore small hops.")]
    [SerializeField] private float verticalThreshold = 1f;

    [Tooltip("How far (in units) the character must fall before the Fall trigger shows the trail. A normal jump falls about 4 units.")]
    [SerializeField] private float minFallDistance = 5f;

    private struct Sample
    {
        public float time;
        public Vector3 position;
        public Sprite sprite;
        public bool flipX;
    }

    private const int HistorySize = 128;
    private readonly Sample[] history = new Sample[HistorySize];
    private int newest = -1;
    private int recorded;

    private SpriteRenderer source;
    private Rigidbody2D body;
    private HeroController hero;
    private Animator animator;
    private int[] topSpeedHashes;
    private SpriteRenderer[] ghosts;
    private Transform container;

    private float intensity;
    private float activeUntil;
    private bool wasMoving;
    private bool wasRising;
    private bool wasFalling;
    private float fallStartY;
    private bool lastFlip;

    private void Awake()
    {
        source = GetComponentInChildren<SpriteRenderer>();
        body = GetComponent<Rigidbody2D>();
        hero = GetComponent<HeroController>();
        animator = GetComponentInChildren<Animator>();
        topSpeedHashes = new int[topSpeedStates.Length];
        for (int i = 0; i < topSpeedStates.Length; i++) topSpeedHashes[i] = Animator.StringToHash(topSpeedStates[i]);
        lastFlip = source.flipX;
        CreateGhosts();
    }

    public void Clear()
    {
        newest = -1;
        recorded = 0;
        activeUntil = 0f;
        intensity = 0f;
        HideGhosts();
    }

    private void OnDisable()
    {
        intensity = 0f;
        HideGhosts();
    }

    // The ghosts live outside the character, so when a scene unloads they can be destroyed before it is.
    private void HideGhosts()
    {
        if (ghosts == null) return;
        foreach (SpriteRenderer ghost in ghosts)
        {
            if (ghost != null) ghost.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (container != null) Destroy(container.gameObject);
    }

    private void LateUpdate()
    {
        Record();
        DetectTriggers();
        UpdateIntensity();
        UpdateGhosts();
    }

    private void CreateGhosts()
    {
        container = new GameObject($"{name} Afterimages").transform;
        ghosts = new SpriteRenderer[ghostCount];

        for (int i = 0; i < ghostCount; i++)
        {
            var ghost = new GameObject($"Ghost {i + 1}").AddComponent<SpriteRenderer>();
            ghost.transform.SetParent(container, false);
            ghost.sharedMaterial = ghostMaterial != null ? ghostMaterial : source.sharedMaterial;
            ghost.sortingLayerID = source.sortingLayerID;
            ghost.sortingOrder = source.sortingOrder - 1 - i;
            ghost.enabled = false;
            ghosts[i] = ghost;
        }
    }

    private void Record()
    {
        newest = (newest + 1) % HistorySize;
        history[newest] = new Sample
        {
            time = Time.time,
            position = source.transform.position,
            sprite = source.sprite,
            flipX = source.flipX,
        };
        recorded = Mathf.Min(recorded + 1, HistorySize);
    }

    private void DetectTriggers()
    {
        Vector2 velocity = body != null ? body.linearVelocity : Vector2.zero;
        bool airborne = hero == null || !hero.IsGrounded;

        bool moving = Mathf.Abs(velocity.x) > moveThreshold;
        bool turned = source.flipX != lastFlip;
        bool rising = airborne && velocity.y > verticalThreshold;
        bool falling = airborne && velocity.y < -verticalThreshold;

        if (falling && !wasFalling) fallStartY = transform.position.y;
        bool longFall = falling && fallStartY - transform.position.y >= minFallDistance;

        if ((triggerOnMove && moving && !wasMoving)
            || (triggerOnTurn && turned)
            || (triggerOnJump && rising && !wasRising)
            || (triggerOnFall && longFall)
            || (triggerOnTopSpeed && AtTopSpeed(velocity, airborne)))
        {
            activeUntil = Time.time + activeTime;
        }

        wasMoving = moving;
        wasRising = rising;
        wasFalling = falling;
        lastFlip = source.flipX;
    }

    private bool AtTopSpeed(Vector2 velocity, bool airborne)
    {
        // Full speed along the ground, so climbing a slope still counts as running flat out.
        if (hero == null || airborne || velocity.magnitude < hero.MaxSpeed * topSpeedFraction) return false;
        if (topSpeedHashes.Length == 0) return true;
        if (animator == null) return false;

        int state = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        foreach (int hash in topSpeedHashes)
        {
            if (hash == state) return true;
        }
        return false;
    }

    private void UpdateIntensity()
    {
        if (Time.time < activeUntil)
            intensity = 1f;
        else
            intensity = Mathf.MoveTowards(intensity, 0f, Time.deltaTime / Mathf.Max(fadeTime, 0.001f));
    }

    private void UpdateGhosts()
    {
        for (int i = 0; i < ghosts.Length; i++)
        {
            SpriteRenderer ghost = ghosts[i];
            if (intensity <= 0f || !TryGetSample(Time.time - (i + 1) * ghostSpacing, out Sample sample) || sample.sprite == null)
            {
                ghost.enabled = false;
                continue;
            }

            float fade = 1f - (float)i / ghosts.Length;
            ghost.enabled = true;
            ghost.transform.position = sample.position;
            ghost.sprite = sample.sprite;
            ghost.flipX = sample.flipX;
            ghost.color = new Color(tint.r, tint.g, tint.b, startAlpha * fade * intensity);
        }
    }

    private bool TryGetSample(float time, out Sample sample)
    {
        for (int i = 0; i < recorded; i++)
        {
            sample = history[(newest - i + HistorySize) % HistorySize];
            if (sample.time <= time) return true;
        }

        sample = recorded > 0 ? history[(newest - recorded + 1 + HistorySize) % HistorySize] : default;
        return recorded > 0;
    }
}
