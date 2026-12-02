using System.Collections;
using UnityEngine;

// A death that freezes the character solid: part way into the death animation it stops, an icy overlay spreads
// over the body, it trembles, then it shatters into shards and is gone. Put it on a character with a Health.
[RequireComponent(typeof(Health))]
public class FreezeShatterDeath : MonoBehaviour
{
    [Tooltip("How far into the death animation the body freezes: 0 at once, 1 at its last frame.")]
    [SerializeField, Range(0f, 1f)] private float freezeAt = 0.6f;

    [Tooltip("Colour of the ice that covers the body.")]
    [SerializeField] private Color iceColor = new Color(0.55f, 0.85f, 1f, 1f);

    [Tooltip("How strongly the ice covers the body: 0 not at all, 1 a solid colour.")]
    [SerializeField, Range(0f, 1f)] private float iceStrength = 0.65f;

    [Tooltip("Seconds the ice takes to spread over the body.")]
    [SerializeField, Min(0f)] private float freezeTime = 0.35f;

    [Tooltip("Seconds the frozen body trembles before it shatters.")]
    [SerializeField, Min(0f)] private float trembleTime = 0.45f;

    [Tooltip("How far the frozen body trembles, in units.")]
    [SerializeField, Min(0f)] private float trembleSize = 0.05f;

    [Header("Shatter")]
    [Tooltip("Columns and rows of shards the body breaks into.")]
    [SerializeField] private Vector2Int shards = new Vector2Int(7, 9);

    [SerializeField] private float shatterForce = 6f;
    [SerializeField] private float shardLifetime = 1.4f;
    [SerializeField] private float shardGravity = 12f;

    [Header("Sound")]
    [Tooltip("Played as the body freezes.")]
    [SerializeField] private AudioClip freezeSound;

    [Tooltip("Played as the body shatters.")]
    [SerializeField] private AudioClip shatterSound;

    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    private const string GlowMaterialResource = "SpriteGlow";
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    private Health health;
    private SpriteRenderer body;
    private Animator animator;

#if UNITY_EDITOR
    private void Reset()
    {
        shatterSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound Effects/crumble_break.wav");
    }
#endif

    private void Awake()
    {
        health = GetComponent<Health>();
        body = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        health.Died += OnDied;
    }

    private void OnDisable()
    {
        health.Died -= OnDied;
    }

    private void OnDied()
    {
        StartCoroutine(FreezeAndShatter());
    }

    private IEnumerator FreezeAndShatter()
    {
        yield return new WaitForSeconds(DeathAnimationLength() * freezeAt);

        // Frozen mid-fall: no more animation or sliding.
        if (animator != null) animator.speed = 0f;
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
        Play(freezeSound);

        // The ice is a copy of the body drawn in one colour over it, so nothing that recolours the body undoes it.
        SpriteRenderer ice = CreateIce(out Material iceMaterial);
        for (float t = 0f; t < freezeTime; t += Time.deltaTime)
        {
            SetIce(ice, iceMaterial, iceStrength * t / freezeTime);
            yield return null;
        }
        SetIce(ice, iceMaterial, iceStrength);

        Vector3 rest = body.transform.localPosition;
        for (float t = 0f; t < trembleTime; t += Time.deltaTime)
        {
            body.transform.localPosition = rest + (Vector3)(Random.insideUnitCircle * trembleSize);
            yield return null;
        }
        body.transform.localPosition = rest;

        SpriteShatter.Spawn(body, Mathf.Max(1, shards.x), Mathf.Max(1, shards.y), shatterForce, shardLifetime, shardGravity,
            Color.Lerp(Color.white, iceColor, iceStrength));
        Play(shatterSound);

        // Hidden in a way the character's own scripts don't switch back on.
        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>()) part.forceRenderingOff = true;
        var trail = GetComponent<AfterimageTrail>();
        if (trail != null) trail.Clear();
        if (trail != null) trail.enabled = false;
        if (ice != null) Destroy(ice.gameObject);
        if (iceMaterial != null) Destroy(iceMaterial);
    }

    private SpriteRenderer CreateIce(out Material material)
    {
        material = null;
        Material source = Resources.Load<Material>(GlowMaterialResource);
        if (source == null) return null;

        material = new Material(source);
        var ice = new GameObject("Ice").AddComponent<SpriteRenderer>();
        ice.transform.SetParent(body.transform, false);
        ice.sprite = body.sprite;
        ice.flipX = body.flipX;
        ice.sharedMaterial = material;
        ice.sortingLayerID = body.sortingLayerID;
        ice.sortingOrder = body.sortingOrder + 1;
        return ice;
    }

    private void SetIce(SpriteRenderer ice, Material material, float alpha)
    {
        if (ice == null) return;
        ice.sprite = body.sprite;
        ice.flipX = body.flipX;
        material.SetColor(GlowColorId, new Color(iceColor.r, iceColor.g, iceColor.b, alpha));
    }

    private void Play(AudioClip clip)
    {
        Sfx.PlayDetached(clip, transform.position, volume, $"{name} Freeze Sound");
    }

    // Each character's death clip is named after it, e.g. WaterPriestessDeath.
    private float DeathAnimationLength()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return 0f;

        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip != null && clip.name.EndsWith("Death")) return clip.length;
        }
        return 0f;
    }
}
