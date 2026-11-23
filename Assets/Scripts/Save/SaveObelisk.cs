using UnityEngine;

// Rests dim and still until the hero comes near, then rises and bobs in place. Pair it with a SavePoint for the saving itself.
public class SaveObelisk : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("Renderer for the obelisk itself. It is moved up and down, so keep it on its own child object.")]
    [SerializeField] private SpriteRenderer body;

    [Tooltip("Renderer for the shadow on the ground. It narrows while the obelisk floats.")]
    [SerializeField] private SpriteRenderer shadow;

    [Header("Animation")]
    [Tooltip("The obelisk's bob loop. The first frame is the lowest point and doubles as its resting pose.")]
    [SerializeField] private Sprite[] bodyFrames;

    [Tooltip("Shadow frames matching the bob loop frame for frame.")]
    [SerializeField] private Sprite[] shadowFrames;

    [Tooltip("Frames per second of the bob loop.")]
    [SerializeField] private float framesPerSecond = 10f;

    [Header("Waking")]
    [Tooltip("How close (in units) the hero has to come before the obelisk starts to float. Shown as a cyan circle when selected.")]
    [SerializeField] private float wakeDistance = 4f;

    [Tooltip("Seconds it takes to rise to full height, and to settle back down once the hero leaves.")]
    [SerializeField] private float riseTime = 0.8f;

    [Tooltip("How far (in units) the obelisk lifts above its resting spot while floating, on top of the bob.")]
    [SerializeField] private float floatHeight = 0.5f;

    [Tooltip("Width of the shadow while floating, as a fraction of its resting width.")]
    [SerializeField, Range(0f, 1f)] private float floatingShadowWidth = 0.75f;

    [Tooltip("Tint while resting. Darker makes the runes look unlit.")]
    [SerializeField] private Color restingColor = new Color(0.55f, 0.55f, 0.65f);

    [Tooltip("Tint while floating.")]
    [SerializeField] private Color floatingColor = Color.white;

    private HeroController hero;
    private Vector3 bodyRestPosition;
    private Vector3 shadowScale;
    private float rise;
    private float frameTimer;
    private int frame;

    private void Awake()
    {
        bodyRestPosition = body.transform.localPosition;
        shadowScale = shadow.transform.localScale;
        ShowFrame(0);
        Apply(0f);
    }

    private void Update()
    {
        if (hero == null) hero = FindFirstObjectByType<HeroController>();
        bool awake = hero != null && Vector2.Distance(hero.transform.position, transform.position) <= wakeDistance;

        rise = Mathf.MoveTowards(rise, awake ? 1f : 0f, Time.deltaTime / Mathf.Max(riseTime, 0.01f));
        Animate(awake);
        Apply(Mathf.SmoothStep(0f, 1f, rise));
    }

    // Once the hero leaves, the loop plays on until it is back at the first frame, so it settles without a jump.
    private void Animate(bool awake)
    {
        if (bodyFrames.Length == 0 || (!awake && frame == 0))
        {
            frameTimer = 0f;
            return;
        }

        frameTimer += Time.deltaTime * framesPerSecond;
        while (frameTimer >= 1f)
        {
            frameTimer -= 1f;
            ShowFrame((frame + 1) % bodyFrames.Length);
            if (!awake && frame == 0)
            {
                frameTimer = 0f;
                return;
            }
        }
    }

    private void ShowFrame(int index)
    {
        frame = index;
        if (index < bodyFrames.Length) body.sprite = bodyFrames[index];
        if (index < shadowFrames.Length) shadow.sprite = shadowFrames[index];
    }

    private void Apply(float amount)
    {
        body.transform.localPosition = bodyRestPosition + Vector3.up * (floatHeight * amount);
        body.color = Color.Lerp(restingColor, floatingColor, amount);
        shadow.transform.localScale = new Vector3(shadowScale.x * Mathf.Lerp(1f, floatingShadowWidth, amount), shadowScale.y, shadowScale.z);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, wakeDistance);
    }
}
