using UnityEngine;

// Flashes the character white, then gold, when a hit is blocked (Health's Block Facing), e.g. the water
// priestess's ice wall. Draws a glowing copy of the current frame over the sprite with the SpriteGlow material.
[RequireComponent(typeof(Health))]
public class BlockFlash : MonoBehaviour
{
    private const string GlowMaterialResource = "SpriteGlow";
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    [Tooltip("Colour of the first, sharp flash.")]
    [SerializeField] private Color flashColor = Color.white;

    [Tooltip("Colour the flash turns to as it fades.")]
    [SerializeField] private Color fadeColor = new Color(1f, 0.8f, 0.25f);

    [Tooltip("Seconds the flash stays fully white.")]
    [SerializeField] private float flashTime = 0.06f;

    [Tooltip("Seconds it takes to turn gold and fade away afterwards.")]
    [SerializeField] private float fadeTime = 0.3f;

    [Tooltip("How bright the flash is at its peak, 0 to 1.")]
    [SerializeField, Range(0f, 1f)] private float strength = 0.9f;

    [Tooltip("Material that draws a sprite as a solid glowing colour. Leave empty to use SpriteGlow from Resources.")]
    [SerializeField] private Material glowMaterial;

    private Health health;
    private SpriteRenderer body;
    private Transform overlayRoot;
    private SpriteRenderer overlay;
    private Material material;
    private float age = float.PositiveInfinity;

    private void Awake()
    {
        health = GetComponent<Health>();
        body = GetComponent<SpriteRenderer>();
        if (body == null) body = GetComponentInChildren<SpriteRenderer>();
    }

    private void OnEnable()
    {
        health.Blocked += OnBlocked;
    }

    private void OnDisable()
    {
        health.Blocked -= OnBlocked;
        if (overlayRoot != null) overlayRoot.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }

    private void OnBlocked(Vector2 source)
    {
        if (overlay == null && !BuildOverlay()) return;

        // An enemy pressing against her blocks every frame; restarting only after the white part keeps it pulsing.
        if (age < flashTime) return;
        age = 0f;
        overlayRoot.gameObject.SetActive(true);
    }

    private bool BuildOverlay()
    {
        Material source = glowMaterial != null ? glowMaterial : Resources.Load<Material>(GlowMaterialResource);
        if (source == null || body == null)
        {
            Debug.LogWarning($"{name}: no {GlowMaterialResource} material found, so the block flash is turned off.", this);
            enabled = false;
            return false;
        }

        overlayRoot = new GameObject("Block Flash").transform;
        overlayRoot.SetParent(body.transform, false);
        overlay = overlayRoot.gameObject.AddComponent<SpriteRenderer>();
        material = new Material(source);
        overlay.sharedMaterial = material;
        overlay.sortingLayerID = body.sortingLayerID;
        overlay.sortingOrder = body.sortingOrder + 2;
        overlayRoot.gameObject.SetActive(false);
        return true;
    }

    // Follows the current frame. The glow shader ignores flipX, so facing is mirrored with the scale instead.
    private void LateUpdate()
    {
        if (overlay == null || !overlayRoot.gameObject.activeSelf) return;

        age += Time.deltaTime;
        if (age >= flashTime + fadeTime)
        {
            overlayRoot.gameObject.SetActive(false);
            return;
        }

        float fade = Mathf.Clamp01((age - flashTime) / Mathf.Max(fadeTime, 0.001f));
        Color color = Color.Lerp(flashColor, fadeColor, Mathf.Clamp01(fade * 2f));
        color.a = strength * (1f - fade);

        overlayRoot.localScale = new Vector3(body.flipX ? -1f : 1f, 1f, 1f);
        overlay.sprite = body.sprite;
        overlay.enabled = body.enabled;
        material.SetColor(GlowColorId, color);
    }
}
