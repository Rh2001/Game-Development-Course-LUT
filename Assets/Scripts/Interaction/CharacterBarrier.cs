using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// A wall only one character can open, or anyone carrying a given item (a key). Anyone else who interacts with it
// gets a hint in a speech bubble, and further lines on interacting again; the right character makes it shake,
// sink into the ground and clear the way.
// When the object has no colliders of its own, they're fitted to the sprites under it.
[DisallowMultipleComponent]
public class CharacterBarrier : MonoBehaviour, IInteractable
{
    [Header("Opening")]
    [Tooltip("Character Id of the character who can open the barrier.")]
    [SerializeField] private string opensFor = "water_priestess";

    [Tooltip("Opens for anyone carrying this item instead of for one character.")]
    [SerializeField] private ItemDefinition opensWithItem;

    [Tooltip("Said in a speech bubble by any other character who tries the barrier.")]
    [SerializeField, TextArea(2, 4)] private string hint = "Water never strikes a blow, yet no stone survives its memory";

    [Tooltip("Said after the hint, one line each time the hero interacts again.")]
    [SerializeField, TextArea(2, 4)] private string[] moreHints = new string[0];

    private int hintPage;

    [Tooltip("Name the barrier's open state is saved under.")]
    [SerializeField] private string saveId = "";

    [Tooltip("How far out from the barrier's sides the hero can stand and still interact with it, in units.")]
    [SerializeField, Min(0f)] private float reach = 1.5f;

    [Header("Glow")]
    [Tooltip("Colour of the glow around the barrier.")]
    [SerializeField] private Color glowColor = new Color(0.35f, 1f, 0.45f);

    [Tooltip("How bright the halo around the barrier's outline is.")]
    [SerializeField, Range(0f, 1f)] private float haloStrength = 0.55f;

    [Tooltip("How strongly the glow tints the barrier itself.")]
    [SerializeField, Range(0f, 1f)] private float tintStrength = 0.15f;

    [Tooltip("How far the halo reaches past the barrier's outline, in units.")]
    [SerializeField, Min(0f)] private float haloSize = 0.15f;

    [Tooltip("Glow pulses per second.")]
    [SerializeField, Min(0f)] private float pulseSpeed = 0.6f;

    [Tooltip("Material that draws a sprite as a solid glowing colour.")]
    [SerializeField] private Material glowMaterial;

    [Header("Shake And Sink")]
    [Tooltip("Seconds the barrier shakes before it starts to sink.")]
    [SerializeField, Min(0f)] private float shakeTime = 0.9f;

    [Tooltip("How far the barrier jitters while shaking, in art pixels.")]
    [SerializeField] private Vector2Int shakePixels = new Vector2Int(2, 1);

    [Tooltip("How many times per second the barrier jitters to a new spot.")]
    [SerializeField, Min(1f)] private float shakeRate = 30f;

    [Tooltip("Seconds the barrier takes to sink all the way into the ground.")]
    [SerializeField, Min(0.05f)] private float sinkTime = 1.6f;

    [Header("Sound")]
    [Tooltip("Mixer group the barrier's sounds play through.")]
    [SerializeField] private AudioMixerGroup output;

    [Tooltip("Looped while the barrier shakes and sinks.")]
    [SerializeField] private AudioClip rumbleLoop;

    [Tooltip("Volume of the rumble.")]
    [SerializeField, Range(0f, 1f)] private float rumbleVolume = 0.8f;

    [Tooltip("Played when the barrier has sunk all the way.")]
    [SerializeField] private AudioClip openedSound;

    [Tooltip("Volume of the sound played once it's open.")]
    [SerializeField, Range(0f, 1f)] private float openedVolume = 0.6f;

    private const string GlowMaterialResource = "SpriteGlow";
    private const float RumbleFadeTime = 0.25f;
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    private static readonly Vector2[] HaloDirections =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.71f, 0.71f), new Vector2(-0.71f, 0.71f), new Vector2(0.71f, -0.71f), new Vector2(-0.71f, -0.71f),
    };

    private class Part
    {
        public SpriteRenderer renderer;
        public Vector3 home;
        public SpriteRenderer tint;
        public SpriteRenderer[] halo;
    }

    private readonly List<Part> parts = new List<Part>();
    private readonly List<Object> created = new List<Object>();

    private Collider2D blocker;
    private Collider2D area;
    private InteractionPrompt prompt;
    private AudioSource rumbleSource;
    private AudioSource oneShotSource;
    private Material haloMaterial;
    private Material tintMaterial;
    private SpeechBubble bubble;
    private Bounds shape;
    private float artPixel;
    private float glowFade = 1f;
    private bool opening;
    private bool audioPaused;

#if UNITY_EDITOR
    private const string DefaultRumble = "Assets/Sound Effects/crumble_shake_loop.wav";
    private const string DefaultOpened = "Assets/Sound Effects/drawbridge_slam.wav";

    private void Reset()
    {
        output = VolumeSettings.SfxGroup;
        rumbleLoop = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultRumble);
        openedSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultOpened);
    }
#endif

    private void Awake()
    {
        foreach (SpriteRenderer renderer in GetComponentsInChildren<SpriteRenderer>())
        {
            if (renderer.enabled && renderer.sprite != null)
                parts.Add(new Part { renderer = renderer, home = renderer.transform.localPosition });
        }
        if (parts.Count == 0)
        {
            Debug.LogWarning($"{name}: no sprites under the barrier, so it does nothing.", this);
            enabled = false;
            return;
        }

        shape = parts[0].renderer.bounds;
        foreach (Part part in parts) shape.Encapsulate(part.renderer.bounds);
        Sprite first = parts[0].renderer.sprite;
        artPixel = Mathf.Abs(parts[0].renderer.transform.lossyScale.x) / first.pixelsPerUnit;

        FindColliders();
        prompt = GetComponent<InteractionPrompt>();
        if (prompt == null) prompt = gameObject.AddComponent<InteractionPrompt>();

        AudioMixerGroup group = output != null ? output : VolumeSettings.SfxGroup;
        rumbleSource = CreateSource(group);
        oneShotSource = CreateSource(group);

        BuildGlow();
    }

    // Loading a save restores the world state before Start, so a barrier opened in that save starts open.
    private void Start()
    {
        if (WorldState.IsSet(SaveKey))
        {
            ShowOpen();
            return;
        }

        var any = FindFirstObjectByType<HeroController>();
        if (any != null) SpeechBubbleFor(any).Prewarm(moreHints != null && moreHints.Length > 0 ? hint + "\n" + string.Join("\n", moreHints) : hint);
    }

    private string SaveKey => !string.IsNullOrEmpty(saveId) ? saveId : WorldState.SceneKey("barrier", this);

    private void ShowOpen()
    {
        opening = true;
        glowFade = 0f;
        blocker.enabled = false;
        area.enabled = false;
        if (prompt != null) prompt.enabled = false;
        foreach (Part part in parts) part.renderer.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        foreach (Object made in created)
        {
            if (made != null) Destroy(made);
        }
    }

    private AudioSource CreateSource(AudioMixerGroup group)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = group;
        return source;
    }

    // Colliders already on the object are used as they are: a solid one blocks the way and a trigger is the
    // area the hero has to stand in. Whichever is missing is fitted to the barrier's sprites.
    private void FindColliders()
    {
        foreach (Collider2D own in GetComponents<Collider2D>())
        {
            if (own.isTrigger) area = area != null ? area : own;
            else blocker = blocker != null ? blocker : own;
        }

        if (blocker == null) blocker = FitBox(shape, false);
        if (area == null)
        {
            Bounds reachable = shape;
            reachable.Expand(new Vector3(reach * 2f, 0.5f, 0f));
            area = FitBox(reachable, true);
        }
    }

    private BoxCollider2D FitBox(Bounds world, bool trigger)
    {
        var box = gameObject.AddComponent<BoxCollider2D>();
        Vector3 scale = transform.lossyScale;
        box.isTrigger = trigger;
        box.offset = transform.InverseTransformPoint(world.center);
        box.size = new Vector2(world.size.x / Mathf.Abs(scale.x), world.size.y / Mathf.Abs(scale.y));
        return box;
    }

    private void BuildGlow()
    {
        Material source = glowMaterial != null ? glowMaterial : Resources.Load<Material>(GlowMaterialResource);
        if (source == null)
        {
            Debug.LogWarning($"{name}: no {GlowMaterialResource} material found, so the barrier doesn't glow.", this);
            return;
        }

        haloMaterial = new Material(source);
        tintMaterial = new Material(source);
        created.Add(haloMaterial);
        created.Add(tintMaterial);

        // The barrier is lifted two steps so its halo fits between it and the wall behind it.
        foreach (Part part in parts)
        {
            SpriteRenderer body = part.renderer;
            body.sortingOrder += 2;
            part.tint = CreateGlowCopy(body, "Glow Tint", tintMaterial, body.sortingOrder + 1);
            part.halo = new SpriteRenderer[HaloDirections.Length];
            for (int i = 0; i < part.halo.Length; i++)
                part.halo[i] = CreateGlowCopy(body, $"Glow Halo {i + 1}", haloMaterial, body.sortingOrder - 1);
        }
        UpdateGlow();
    }

    // The glow shader ignores flipX, so a flipped sprite's copies are mirrored with their scale instead.
    private static SpriteRenderer CreateGlowCopy(SpriteRenderer body, string copyName, Material material, int order)
    {
        var copy = new GameObject(copyName).AddComponent<SpriteRenderer>();
        copy.transform.SetParent(body.transform, false);
        copy.transform.localScale = new Vector3(body.flipX ? -1f : 1f, body.flipY ? -1f : 1f, 1f);
        copy.sprite = body.sprite;
        copy.sharedMaterial = material;
        copy.sortingLayerID = body.sortingLayerID;
        copy.sortingOrder = order;
        return copy;
    }

    private void Update()
    {
        PauseSoundWhileFrozen();
        UpdateGlow();
    }

    public void Interact(HeroController hero)
    {
        if (opening || hero == null) return;

        bool canOpen = opensWithItem != null
            ? hero.Inventory != null && hero.Inventory.Count(opensWithItem) > 0
            : hero.CharacterId == opensFor;
        if (canOpen)
        {
            StartCoroutine(Open());
            return;
        }

        // The hint, then each of the further lines in turn; the bubble closes after the last.
        bubble = SpeechBubbleFor(hero);
        bool reading = bubble.IsShowing && bubble.Owner == this;
        hintPage = reading ? hintPage + 1 : 0;
        int lines = 1 + (moreHints != null ? moreHints.Length : 0);
        if (hintPage >= lines) bubble.Hide();
        else bubble.Show(hintPage == 0 ? hint : moreHints[hintPage - 1], this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (bubble != null && other.attachedRigidbody != null && other.attachedRigidbody.gameObject == bubble.gameObject)
            HideHint();
    }

    private static SpeechBubble SpeechBubbleFor(HeroController hero)
    {
        var existing = hero.GetComponent<SpeechBubble>();
        return existing != null ? existing : hero.gameObject.AddComponent<SpeechBubble>();
    }

    private void HideHint()
    {
        if (bubble != null && bubble.IsShowing && bubble.Owner == this) bubble.Hide();
    }

    private IEnumerator Open()
    {
        opening = true;
        WorldState.Set(SaveKey);
        HideHint();
        area.enabled = false;
        if (prompt != null) prompt.enabled = false;
        PlayRumble();

        Vector2Int jitter = Vector2Int.zero;
        float nextJitter = 0f;
        float timer = 0f;
        while (timer < shakeTime)
        {
            timer += Time.deltaTime;
            if (timer >= nextJitter)
            {
                nextJitter = timer + 1f / shakeRate;
                jitter = new Vector2Int(Jitter(shakePixels.x, jitter.x), Jitter(shakePixels.y, jitter.y));
            }
            MoveParts((Vector2)jitter * artPixel);
            yield return null;
        }

        MaskBelow(shape.min.y);
        float depth = shape.size.y + haloSize * 2f + artPixel * 2f;
        timer = 0f;
        while (timer < sinkTime)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / sinkTime);
            if (t >= 0.5f) blocker.enabled = false;
            if (timer >= nextJitter)
            {
                nextJitter = timer + 1f / shakeRate;
                jitter = new Vector2Int(Jitter(shakePixels.x, jitter.x), 0);
            }
            glowFade = 1f - t;
            MoveParts(new Vector2(jitter.x * artPixel, -depth * t * t));
            yield return null;
        }

        blocker.enabled = false;
        foreach (Part part in parts) part.renderer.gameObject.SetActive(false);
        if (openedSound != null) oneShotSource.PlayOneShot(openedSound, openedVolume);
        yield return FadeRumble();
    }

    // A random whole-pixel offset that's never the same as the last one, so every jitter is visible.
    private static int Jitter(int range, int previous)
    {
        range = Mathf.Abs(range);
        if (range == 0) return 0;

        int next = Random.Range(-range, range);
        return next >= previous ? next + 1 : next;
    }

    private void MoveParts(Vector2 worldOffset)
    {
        foreach (Part part in parts)
        {
            Transform at = part.renderer.transform;
            Vector3 local = at.parent != null ? at.parent.InverseTransformVector(worldOffset) : (Vector3)worldOffset;
            at.localPosition = part.home + local;
        }
    }

    // Everything of the barrier below its base line is hidden, so it looks like it sinks into the ground.
    private void MaskBelow(float baseLine)
    {
        Texture2D white = Texture2D.whiteTexture;
        Sprite square = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0f), white.width);
        created.Add(square);

        var mask = new GameObject("Barrier Sink Mask").AddComponent<SpriteMask>();
        mask.sprite = square;
        float margin = haloSize * 2f + Mathf.Abs(shakePixels.x) * artPixel * 2f;
        mask.transform.position = new Vector3(shape.center.x, baseLine, transform.position.z);
        mask.transform.localScale = new Vector3(shape.size.x + margin * 2f, shape.size.y + margin * 2f, 1f);
        created.Add(mask.gameObject);

        foreach (Part part in parts)
        {
            part.renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            if (part.tint != null) part.tint.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            if (part.halo == null) continue;
            foreach (SpriteRenderer halo in part.halo) halo.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        }
    }

    private void UpdateGlow()
    {
        if (haloMaterial == null) return;

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * Mathf.PI * 2f);
        haloMaterial.SetColor(GlowColorId, WithAlpha(glowColor, haloStrength * Mathf.Lerp(0.55f, 1f, pulse) * glowFade));
        tintMaterial.SetColor(GlowColorId, WithAlpha(glowColor, tintStrength * Mathf.Lerp(0.3f, 1f, pulse) * glowFade));

        float spread = haloSize * Mathf.Lerp(0.75f, 1.25f, pulse);
        foreach (Part part in parts)
        {
            if (part.halo == null) continue;
            Vector3 scale = part.renderer.transform.lossyScale;
            for (int i = 0; i < part.halo.Length; i++)
            {
                Vector2 offset = HaloDirections[i] * spread;
                part.halo[i].transform.localPosition = new Vector3(offset.x / scale.x, offset.y / scale.y, 0f);
            }
        }
    }

    private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    private void PlayRumble()
    {
        if (rumbleLoop == null) return;

        rumbleSource.clip = rumbleLoop;
        rumbleSource.loop = true;
        rumbleSource.volume = rumbleVolume;
        rumbleSource.Play();
    }

    private IEnumerator FadeRumble()
    {
        while (rumbleSource.isPlaying && rumbleSource.volume > 0f)
        {
            rumbleSource.volume = Mathf.MoveTowards(rumbleSource.volume, 0f, rumbleVolume * Time.deltaTime / RumbleFadeTime);
            yield return null;
        }
        rumbleSource.Stop();
    }

    private void PauseSoundWhileFrozen()
    {
        bool frozen = Time.timeScale == 0f;
        if (frozen == audioPaused) return;

        audioPaused = frozen;
        if (frozen)
        {
            rumbleSource.Pause();
            oneShotSource.Pause();
        }
        else
        {
            rumbleSource.UnPause();
            oneShotSource.UnPause();
        }
    }
}
