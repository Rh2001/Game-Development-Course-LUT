using System.Collections;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(HeroStats))]
public class LevelUpPopup : MonoBehaviour
{
    [Header("Text")]
    [Tooltip("The main text that pops up.")]
    [SerializeField] private string message = "LEVEL UP";

    [Tooltip("Show a smaller \"LV x\" line with the new level underneath the message.")]
    [SerializeField] private bool showLevelNumber = true;

    [Tooltip("TextMeshPro font to use. Leave empty for the default TMP font.")]
    [SerializeField] private TMP_FontAsset font;

    [Tooltip("Size of the text. Higher numbers make bigger text.")]
    [SerializeField] private float fontSize = 6f;

    [Tooltip("Use TextMeshPro's bold style. Fonts without a real bold version get a fake bold that also adds space between letters, so leave this off for fonts like FetteUNZ.")]
    [SerializeField] private bool bold;

    [Tooltip("Extra space between letters. Negative values pull letters closer together, positive values push them apart. 0 uses the font's normal spacing.")]
    [SerializeField] private float characterSpacing;

    [Tooltip("Where the text starts, relative to the hero's feet. Y is how high above the hero it appears.")]
    [SerializeField] private Vector2 offset = new Vector2(0f, 3.6f);

    [Tooltip("Colour at the top of each letter. Blends into Bottom Color.")]
    [SerializeField] private Color topColor = new Color(0.92f, 0.82f, 1f);

    [Tooltip("Colour at the bottom of each letter.")]
    [SerializeField] private Color bottomColor = new Color(0.55f, 0.25f, 0.95f);

    [Tooltip("Colour of the outline around the letters.")]
    [SerializeField] private Color outlineColor = new Color(0.1f, 0.02f, 0.15f);

    [Tooltip("Colour of the shine that sweeps across the letters.")]
    [SerializeField] private Color shineColor = new Color(1f, 0.9f, 1f);

    [Tooltip("Thickness of the outline. 0 turns it off.")]
    [SerializeField, Range(0f, 0.5f)] private float outlineWidth = 0.2f;

    [Tooltip("Draw order. Keep this higher than everything else so the text is always on top.")]
    [SerializeField] private int sortingOrder = 200;

    [Header("Animation")]
    [Tooltip("Seconds between each letter starting to pop in. Lower makes the letters appear faster.")]
    [SerializeField] private float letterDelay = 0.04f;

    [Tooltip("Seconds each letter takes to spring to full size.")]
    [SerializeField] private float letterPopTime = 0.25f;

    [Tooltip("Seconds the text stays fully visible after every letter has appeared.")]
    [SerializeField] private float holdTime = 1.1f;

    [Tooltip("Seconds the text takes to fade out at the end.")]
    [SerializeField] private float fadeTime = 0.4f;

    [Tooltip("How far (in units) the text floats upwards over its whole lifetime.")]
    [SerializeField] private float riseDistance = 0.6f;

    [Tooltip("How high (in units) the letters bob up and down in the wave. 0 turns the wave off.")]
    [SerializeField] private float waveHeight = 0.12f;

    [Tooltip("How fast the wave moves through the letters.")]
    [SerializeField] private float waveSpeed = 6f;

    [Tooltip("How often the white shine sweeps across the letters. Higher means more often.")]
    [SerializeField] private float shineSpeed = 3f;

    [Header("Pause")]
    [Tooltip("Freeze the game while the text pops up. The text and sound keep playing.")]
    [SerializeField] private bool pauseGame = true;

    [Tooltip("Real-time seconds the game stays frozen. The text keeps fading out after the game resumes.")]
    [SerializeField] private float pauseDuration = 1f;

    [Header("Sound")]
    [Tooltip("Sounds to play on level up. One is picked at random each time. Plays through the SFX volume slider.")]
    [SerializeField] private AudioClip[] levelUpSounds;

    [Tooltip("Volume of the level up sound, on top of the SFX volume setting.")]
    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    [Header("Hero Glow")]
    [Tooltip("Make the hero glow while leveling up.")]
    [SerializeField] private bool glowHero = true;

    [Tooltip("Colour of the flash drawn over the hero.")]
    [SerializeField] private Color glowColor = new Color(0.85f, 0.65f, 1f);

    [Tooltip("Colour of the halo around the hero's outline.")]
    [SerializeField] private Color auraColor = new Color(0.6f, 0.3f, 1f);

    [Tooltip("How strongly the flash lights up the hero at its brightest. 0 turns the flash off.")]
    [SerializeField, Range(0f, 1f)] private float overlayStrength = 0.7f;

    [Tooltip("How bright the halo around the hero is. 0 turns the halo off.")]
    [SerializeField, Range(0f, 1f)] private float auraStrength = 0.6f;

    [Tooltip("How far (in units) the halo extends past the hero's outline. 0.0625 is one art pixel.")]
    [SerializeField] private float auraSize = 0.125f;

    [Tooltip("Real-time seconds the glow lasts, including fading in and out.")]
    [SerializeField] private float glowDuration = 1.6f;

    [Tooltip("Seconds the glow takes to reach full brightness.")]
    [SerializeField] private float glowFadeIn = 0.1f;

    [Tooltip("Seconds the glow takes to fade away at the end.")]
    [SerializeField] private float glowFadeOut = 0.5f;

    [Tooltip("Glow pulses per second.")]
    [SerializeField] private float glowPulseSpeed = 4f;

    [Tooltip("Material used for the glow. Leave empty to use the SpriteGlow material in Assets/Effects/Resources.")]
    [SerializeField] private Material glowMaterial;

    private const string GlowMaterialResource = "SpriteGlow";
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    private static readonly Vector2[] AuraDirections =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.71f, 0.71f), new Vector2(-0.71f, 0.71f), new Vector2(0.71f, -0.71f), new Vector2(-0.71f, -0.71f),
    };

    private SpriteRenderer heroSprite;
    private Transform glowRoot;
    private SpriteRenderer glowOverlay;
    private SpriteRenderer[] glowAura;
    private readonly System.Collections.Generic.List<Material> glowMaterials = new System.Collections.Generic.List<Material>();
    private Coroutine glowRoutine;

    private HeroStats stats;
    private HeroController hero;
    private Transform root;
    private TextMeshPro text;
    private AudioSource audioSource;
    private TMP_MeshInfo[] cachedMesh;

    private Coroutine showRoutine;
    private Coroutine pauseRoutine;
    private float pausedTimeScale = 1f;
    private bool restoreInput;
    private int lastSoundFrame = -1;

    private void Awake()
    {
        stats = GetComponent<HeroStats>();
        hero = GetComponent<HeroController>();
        heroSprite = GetComponent<SpriteRenderer>();
        if (heroSprite == null) heroSprite = GetComponentInChildren<SpriteRenderer>();

        Build();
        BuildGlow();
    }

    private void OnDestroy()
    {
        foreach (Material material in glowMaterials) Destroy(material);
    }

    private void OnEnable()
    {
        stats.LeveledUp += OnLeveledUp;
    }

    private void OnDisable()
    {
        stats.LeveledUp -= OnLeveledUp;
        Resume();
        showRoutine = null;
        glowRoutine = null;
        if (root != null) root.gameObject.SetActive(false);
        if (glowRoot != null) glowRoot.gameObject.SetActive(false);
    }

    private void Start()
    {
        StartCoroutine(Prewarm());
    }

    private void OnLeveledUp(int level)
    {
        if (showRoutine != null) StopCoroutine(showRoutine);
        showRoutine = StartCoroutine(Show(level));

        if (pauseGame && pauseRoutine == null)
            pauseRoutine = StartCoroutine(PauseGame());

        if (glowRoot != null)
        {
            if (glowRoutine != null) StopCoroutine(glowRoutine);
            glowRoutine = StartCoroutine(Glow());
        }

        PlaySound();
    }

    private void BuildGlow()
    {
        if (!glowHero || heroSprite == null) return;

        Material material = glowMaterial != null ? glowMaterial : Resources.Load<Material>(GlowMaterialResource);
        if (material == null)
        {
            Debug.LogWarning($"{name}: no glow material found, so the level up glow is turned off.", this);
            return;
        }

        glowRoot = new GameObject("Level Up Glow").transform;
        glowRoot.SetParent(heroSprite.transform, false);

        glowOverlay = CreateGlowRenderer("Overlay", material, heroSprite.sortingOrder + 1);
        glowAura = new SpriteRenderer[AuraDirections.Length];
        for (int i = 0; i < glowAura.Length; i++)
            glowAura[i] = CreateGlowRenderer($"Aura {i + 1}", material, heroSprite.sortingOrder - 1);

        glowRoot.gameObject.SetActive(false);
    }

    private SpriteRenderer CreateGlowRenderer(string rendererName, Material material, int order)
    {
        var glow = new GameObject(rendererName).AddComponent<SpriteRenderer>();
        glow.transform.SetParent(glowRoot, false);

        var instance = new Material(material);
        glowMaterials.Add(instance);
        glow.sharedMaterial = instance;
        glow.sortingLayerID = heroSprite.sortingLayerID;
        glow.sortingOrder = order;
        return glow;
    }

    private IEnumerator Glow()
    {
        glowRoot.gameObject.SetActive(true);
        float elapsed = 0f;

        while (elapsed < glowDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float fadeIn = Mathf.Clamp01(elapsed / Mathf.Max(glowFadeIn, 0.001f));
            float fadeOut = 1f - Mathf.Clamp01((elapsed - (glowDuration - glowFadeOut)) / Mathf.Max(glowFadeOut, 0.001f));
            float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * glowPulseSpeed * Mathf.PI * 2f);

            UpdateGlow(fadeIn * fadeOut, pulse);
            yield return null;
        }

        glowRoot.gameObject.SetActive(false);
        glowRoutine = null;
    }

    // The glow copies the hero's current frame. Facing is mirrored with the parent's scale
    // because the glow shader ignores the SpriteRenderer's flipX.
    private void UpdateGlow(float strength, float pulse)
    {
        glowRoot.localScale = new Vector3(heroSprite.flipX ? -1f : 1f, 1f, 1f);
        Sprite frame = heroSprite.sprite;

        SetGlow(glowOverlay, frame, glowColor, overlayStrength * strength * Mathf.Lerp(0.35f, 1f, pulse));

        float spread = auraSize * Mathf.Lerp(0.7f, 1.3f, pulse);
        for (int i = 0; i < glowAura.Length; i++)
        {
            glowAura[i].transform.localPosition = AuraDirections[i] * spread;
            SetGlow(glowAura[i], frame, auraColor, auraStrength * strength);
        }
    }

    private static void SetGlow(SpriteRenderer glow, Sprite frame, Color color, float alpha)
    {
        glow.sprite = frame;
        glow.sharedMaterial.SetColor(GlowColorId, new Color(color.r, color.g, color.b, alpha));
    }

    private void Build()
    {
        var popup = new GameObject("Level Up Popup");
        text = popup.AddComponent<TextMeshPro>();

        root = popup.transform;
        root.SetParent(transform, false);
        root.localPosition = offset;

        if (font != null) text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.characterSpacing = characterSpacing;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = new Vector2(20f, 5f);
        text.enableVertexGradient = true;
        text.colorGradient = new VertexGradient(topColor, topColor, bottomColor, bottomColor);
        text.outlineWidth = outlineWidth;
        text.outlineColor = outlineColor;
        text.sortingOrder = sortingOrder;

        audioSource = root.gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;

        root.gameObject.SetActive(false);
    }

    // Draws the text once while invisible so the font and shader are loaded before the first level up.
    private IEnumerator Prewarm()
    {
        root.gameObject.SetActive(true);
        SetText(stats.Level);
        Animate(0f, 0f);

        if (glowRoot != null)
        {
            glowRoot.gameObject.SetActive(true);
            UpdateGlow(0f, 0f);
        }

        yield return null;

        if (showRoutine == null) root.gameObject.SetActive(false);
        if (glowRoutine == null && glowRoot != null) glowRoot.gameObject.SetActive(false);
    }

    private IEnumerator Show(int level)
    {
        root.gameObject.SetActive(true);
        SetText(level);

        float popEnd = Mathf.Max(0, text.textInfo.characterCount - 1) * letterDelay + letterPopTime;
        float total = popEnd + holdTime + fadeTime;
        float elapsed = 0f;

        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;

            float fade = 1f - Mathf.Clamp01((elapsed - popEnd - holdTime) / fadeTime);
            float rise = riseDistance * EaseOutCubic(Mathf.Clamp01(elapsed / total));
            root.localPosition = offset + Vector2.up * rise;

            Animate(elapsed, fade);
            yield return null;
        }

        root.gameObject.SetActive(false);
        showRoutine = null;
    }

    private void SetText(int level)
    {
        text.text = showLevelNumber ? $"{message}\n<size=55%>LV {level}</size>" : message;
        text.ForceMeshUpdate();
        cachedMesh = text.textInfo.CopyMeshInfoVertexData();
    }

    // Moves and recolours each letter's four vertices from a cached copy of the original mesh:
    // a staggered springy pop-in, a travelling wave, and a shine sweeping across the letters.
    private void Animate(float elapsed, float fade)
    {
        TMP_TextInfo info = text.textInfo;
        Color32 shineTint = shineColor;

        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];
            if (!character.isVisible) continue;

            int material = character.materialReferenceIndex;
            int first = character.vertexIndex;
            Vector3[] sourceVertices = cachedMesh[material].vertices;
            Color32[] sourceColors = cachedMesh[material].colors32;
            Vector3[] vertices = info.meshInfo[material].vertices;
            Color32[] colors = info.meshInfo[material].colors32;

            float pop = Mathf.Clamp01((elapsed - i * letterDelay) / letterPopTime);
            float scale = EaseOutBack(pop);
            float wave = Mathf.Sin(elapsed * waveSpeed - i * 0.5f) * waveHeight * pop;
            var lift = new Vector3(0f, wave - (1f - pop) * 0.3f, 0f);
            float shine = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(elapsed * shineSpeed - i * 0.35f)), 12f) * 0.8f;
            Vector3 center = (sourceVertices[first] + sourceVertices[first + 2]) * 0.5f;

            for (int v = first; v < first + 4; v++)
            {
                vertices[v] = center + (sourceVertices[v] - center) * scale + lift;

                Color32 color = Color32.Lerp(sourceColors[v], shineTint, shine);
                color.a = (byte)(sourceColors[v].a * pop * fade);
                colors[v] = color;
            }
        }

        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
    }

    private IEnumerator PauseGame()
    {
        pausedTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        restoreInput = hero != null && hero.InputEnabled;
        if (restoreInput) hero.SetInputEnabled(false);

        yield return new WaitForSecondsRealtime(pauseDuration);
        Resume();
    }

    private void Resume()
    {
        if (pauseRoutine == null) return;

        Time.timeScale = pausedTimeScale > 0f ? pausedTimeScale : 1f;
        if (restoreInput && hero != null) hero.SetInputEnabled(true);
        pauseRoutine = null;
    }

    private void PlaySound()
    {
        if (levelUpSounds == null || levelUpSounds.Length == 0 || Time.frameCount == lastSoundFrame) return;

        AudioClip clip = levelUpSounds[Random.Range(0, levelUpSounds.Length)];
        if (clip == null) return;

        lastSoundFrame = Time.frameCount;
        audioSource.PlayOneShot(clip, volume);
    }

    private static float EaseOutBack(float t)
    {
        const float overshoot = 1.70158f;
        float p = t - 1f;
        return 1f + (overshoot + 1f) * p * p * p + overshoot * p * p;
    }

    private static float EaseOutCubic(float t)
    {
        float p = 1f - t;
        return 1f - p * p * p;
    }
}
