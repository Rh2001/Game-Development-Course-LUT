using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHUD : MonoBehaviour
{
    [Header("Hero")]
    [Tooltip("The hero whose stats are shown. Leave empty to find the hero in the scene automatically.")]
    [SerializeField] private HeroStats hero;

    [Header("Health")]
    [Tooltip("Text showing the hero's health as a number.")]
    [SerializeField] private TMP_Text healthText;

    [Tooltip("How the health number is written. {0} is current health, {1} is max health. Examples: \"{0}\", \"HP {0}\", \"{0}/{1}\".")]
    [SerializeField] private string healthFormat = "{0}";

    [Tooltip("Optional health bar. Its Image Type must be Filled.")]
    [SerializeField] private Image healthBar;

    [Tooltip("Colour of the health number normally.")]
    [SerializeField] private Color healthColor = Color.white;

    [Tooltip("Colour of the health number when health is low.")]
    [SerializeField] private Color lowHealthColor = new Color(1f, 0.3f, 0.3f);

    [Tooltip("Health counts as low at or below this share of max health. 0.25 means a quarter.")]
    [SerializeField, Range(0f, 1f)] private float lowHealthThreshold = 0.25f;

    [Header("Mana")]
    [Tooltip("Mana bar. Its Image Type must be Filled (Fill Method Horizontal).")]
    [SerializeField] private Image manaBar;

    [Tooltip("Optional text showing mana as numbers.")]
    [SerializeField] private TMP_Text manaText;

    [Tooltip("How the mana text is written. {0} is current mana, {1} is max mana.")]
    [SerializeField] private string manaFormat = "MP {0}/{1}";

    [Header("Hearts")]
    [Tooltip("Text showing how many hearts the hero has.")]
    [SerializeField] private TMP_Text heartsText;

    [Tooltip("How the hearts count is written. {0} is the number of hearts. Example: \"{0:00}\" always shows two digits.")]
    [SerializeField] private string heartsFormat = "{0}";

    [Tooltip("The heart icon image. It glows while hearts are at their maximum.")]
    [SerializeField] private Image heartsIcon;

    [Header("Level")]
    [Tooltip("Optional text showing the hero's level.")]
    [SerializeField] private TMP_Text levelText;

    [Tooltip("How the level is written. {0} is the level.")]
    [SerializeField] private string levelFormat = "LV {0}";

    [Header("Animation")]
    [Tooltip("How fast the health and mana numbers count up or down to their new value, in points per second. 0 changes them instantly.")]
    [SerializeField] private float countSpeed = 60f;

    [Tooltip("How fast bars slide to their new fill, as a share of the full bar per second. 0 changes them instantly.")]
    [SerializeField] private float barSpeed = 1.5f;

    [Header("Full Glow")]
    [Tooltip("Glow colour of the heart icon while hearts are at their maximum.")]
    [SerializeField] private Color heartsGlowColor = new Color(1f, 0.8f, 0.45f);

    [Tooltip("Glow colour of the mana bar while mana is full.")]
    [SerializeField] private Color manaGlowColor = new Color(0.55f, 0.85f, 1f);

    [Tooltip("How bright the glow gets at the top of each pulse. 0 turns the glow off.")]
    [SerializeField, Range(0f, 1f)] private float glowStrength = 0.7f;

    [Tooltip("Glow pulses per second.")]
    [SerializeField] private float glowPulseSpeed = 1.5f;

    [Tooltip("Material used for the glow. Leave empty to use the UIGlow material in Assets/Effects/Resources.")]
    [SerializeField] private Material glowMaterial;

    private const string GlowMaterialResource = "UIGlow";

    private float shownHealth;
    private float shownMana;
    private float findRetryTime;
    private Image heartsGlow;
    private Image manaGlow;

    private void Start()
    {
        Material material = glowMaterial != null ? glowMaterial : Resources.Load<Material>(GlowMaterialResource);
        heartsGlow = CreateGlow(heartsIcon, material);
        manaGlow = CreateGlow(manaBar, material);

        if (hero == null) hero = FindFirstObjectByType<HeroStats>();
        Bind();
    }

    private void OnDestroy()
    {
        if (hero != null) hero.Changed -= Refresh;
    }

    private void Update()
    {
        if (hero == null)
        {
            if (Time.unscaledTime >= findRetryTime)
            {
                findRetryTime = Time.unscaledTime + 0.5f;
                hero = FindFirstObjectByType<HeroStats>();
                Bind();
            }
            return;
        }

        float step = Time.unscaledDeltaTime;
        shownHealth = CountTowards(shownHealth, hero.Health.Current, step);
        shownMana = CountTowards(shownMana, hero.Mana, step);

        DrawHealth();
        DrawMana(step);
        DrawGlows();
    }

    // A copy of the image, drawn on top with the additive glow material, so it can brighten the original.
    private static Image CreateGlow(Image source, Material material)
    {
        if (source == null || material == null) return null;

        var rect = (RectTransform)new GameObject($"{source.name} Glow", typeof(RectTransform)).transform;
        rect.SetParent(source.rectTransform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var glow = rect.gameObject.AddComponent<Image>();
        glow.sprite = source.sprite;
        glow.type = source.type;
        glow.fillMethod = source.fillMethod;
        glow.fillOrigin = source.fillOrigin;
        glow.preserveAspect = source.preserveAspect;
        glow.raycastTarget = false;
        glow.material = material;
        glow.enabled = false;
        return glow;
    }

    private void DrawGlows()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * glowPulseSpeed * Mathf.PI * 2f);

        SetGlow(heartsGlow, hero.Hearts >= hero.MaxHearts, heartsGlowColor, pulse);

        bool manaFull = hero.Mana >= hero.MaxMana && (manaBar == null || manaBar.fillAmount >= 0.999f);
        SetGlow(manaGlow, manaFull, manaGlowColor, pulse);
        if (manaGlow != null) manaGlow.fillAmount = manaBar.fillAmount;
    }

    private void SetGlow(Image glow, bool show, Color color, float pulse)
    {
        if (glow == null) return;

        glow.enabled = show && glowStrength > 0f;
        if (glow.enabled)
            glow.color = new Color(color.r, color.g, color.b, glowStrength * Mathf.Lerp(0.2f, 1f, pulse));
    }

    private void Bind()
    {
        if (hero == null) return;

        hero.Changed -= Refresh;
        hero.Changed += Refresh;

        shownHealth = hero.Health.Current;
        shownMana = hero.Mana;
        if (healthBar != null) healthBar.fillAmount = Fraction(hero.Health.Current, hero.Health.Max);
        if (manaBar != null) manaBar.fillAmount = Fraction(hero.Mana, hero.MaxMana);

        Refresh();
        DrawHealth();
        DrawMana(0f);
    }

    private void Refresh()
    {
        if (hero == null) return;

        if (heartsText != null) heartsText.text = string.Format(heartsFormat, hero.Hearts);
        if (levelText != null) levelText.text = string.Format(levelFormat, hero.Level);
    }

    private void DrawHealth()
    {
        int current = Mathf.RoundToInt(shownHealth);
        int max = hero.Health.Max;

        if (healthText != null)
        {
            healthText.text = string.Format(healthFormat, current, max);
            healthText.color = Fraction(hero.Health.Current, max) <= lowHealthThreshold ? lowHealthColor : healthColor;
        }

        if (healthBar != null)
            healthBar.fillAmount = SlideTowards(healthBar.fillAmount, Fraction(hero.Health.Current, max), Time.unscaledDeltaTime);
    }

    private void DrawMana(float step)
    {
        int max = hero.MaxMana;

        if (manaText != null)
            manaText.text = string.Format(manaFormat, Mathf.RoundToInt(shownMana), max);

        if (manaBar != null)
            manaBar.fillAmount = SlideTowards(manaBar.fillAmount, Fraction(hero.Mana, max), step);
    }

    private float CountTowards(float shown, int target, float step)
    {
        return countSpeed <= 0f ? target : Mathf.MoveTowards(shown, target, countSpeed * step);
    }

    private float SlideTowards(float fill, float target, float step)
    {
        return barSpeed <= 0f ? target : Mathf.MoveTowards(fill, target, barSpeed * step);
    }

    private static float Fraction(int value, int max)
    {
        return max > 0 ? Mathf.Clamp01((float)value / max) : 0f;
    }
}
