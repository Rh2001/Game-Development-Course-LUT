using System.Collections;
using UnityEngine;

// A ring of blood the Lich calls up on the ground. It glows faintly for a moment as a warning, then erupts and hurts
// the hero if they're standing in it.
[RequireComponent(typeof(SpriteRenderer))]
public class BloodCircle : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [Tooltip("Seconds each frame shows.")]
    [SerializeField] private float[] frameTimes = { 0.06f, 0.07f, 0.07f, 0.08f, 0.09f, 0.09f, 0.09f, 0.09f, 0.08f, 0.08f, 0.09f, 0.09f };
    [Tooltip("Seconds the first frames linger as the warning before it erupts.")]
    [SerializeField] private float warning = 0.75f;
    [Tooltip("The frames it hurts on.")]
    [SerializeField] private Vector2Int hurtFrames = new Vector2Int(4, 8);
    [SerializeField, Min(1)] private int damage = 8;
    [Tooltip("Size of the area it hurts, in units, standing on the ground at its pivot.")]
    [SerializeField] private Vector2 hitSize = new Vector2(3.4f, 2.6f);

    private SpriteRenderer sprite;
    private HeroController hero;
    private bool spent;

    public void Begin(HeroController target)
    {
        hero = target;
        StartCoroutine(Play());
    }

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
    }

    private IEnumerator Play()
    {
        // The warning: the first three frames, slowed and faint.
        sprite.color = new Color(1f, 1f, 1f, 0.55f);
        for (float t = 0f; t < warning; t += Time.deltaTime)
        {
            sprite.sprite = frames[Mathf.Min(2, (int)(t / warning * 3f))];
            yield return null;
        }
        sprite.color = Color.white;

        for (int i = 3; i < frames.Length; i++)
        {
            sprite.sprite = frames[i];
            float time = i < frameTimes.Length ? frameTimes[i] : 0.08f;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                if (!spent && i >= hurtFrames.x && i <= hurtFrames.y) Strike();
                yield return null;
            }
        }
        Destroy(gameObject);
    }

    private void Strike()
    {
        if (hero == null || hero.Stats.Health.IsDead) return;
        var area = new Bounds((Vector2)transform.position + Vector2.up * hitSize.y / 2f, hitSize);
        foreach (Collider2D part in hero.GetComponents<Collider2D>())
        {
            if (part.isTrigger || !part.bounds.Intersects(area)) continue;
            spent = true;
            hero.Stats.Health.TakeDamage(damage, transform.position, Health.OverlapCenter(area, part.bounds));
            return;
        }
    }

    // Called when the Lich is beaten: the ring fades without erupting.
    public void Dispel()
    {
        spent = true;
        StopAllCoroutines();
        StartCoroutine(FadeOut());
    }

    private IEnumerator FadeOut()
    {
        Color c = sprite.color;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime) { sprite.color = new Color(c.r, c.g, c.b, c.a * (1f - t / 0.3f)); yield return null; }
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.position + Vector3.up * hitSize.y / 2f, hitSize);
    }
}
