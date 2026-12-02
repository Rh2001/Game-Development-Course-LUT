using UnityEngine;

// A bed of spikes, e.g. at the bottom of a pit. Touching it hurts the hero and knocks them up towards the nearer
// edge; it can't hurt them again until their invincibility after the hit wears off, which is their chance to
// jump out. Put it on a trigger collider covering the spikes.
[RequireComponent(typeof(Collider2D))]
public class Spikes : MonoBehaviour
{
    [Tooltip("Damage each time the spikes hurt the hero.")]
    [SerializeField, Min(1)] private int damage = 4;

    private Collider2D area;
    private HeroController hero;
    private Collider2D heroBody;

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void Awake()
    {
        area = GetComponent<Collider2D>();
    }

    // Checked every physics step rather than with trigger callbacks: a hero standing still on the spikes stops
    // getting those once their body goes to sleep, and would never be hurt again.
    private void FixedUpdate()
    {
        if (hero == null)
        {
            hero = FindFirstObjectByType<HeroController>();
            if (hero == null) return;
            foreach (Collider2D part in hero.GetComponents<Collider2D>())
                if (!part.isTrigger) { heroBody = part; break; }
        }
        if (heroBody == null || !heroBody.isActiveAndEnabled) return;

        Health health = hero.Stats.Health;
        if (health.IsDead || health.IsInvincible || health.Invulnerable) return;
        if (!area.Distance(heroBody).isOverlapped) return;

        // The knockback pushes away from the source, so put the source on the far side of the hero from the
        // nearer edge: the hit bounces them towards the way out.
        Vector2 heroPosition = hero.transform.position;
        float towardsEdge = heroPosition.x >= area.bounds.center.x ? 1f : -1f;
        Vector2 source = new Vector2(heroPosition.x - towardsEdge * 0.5f, area.bounds.min.y);
        health.TakeDamage(damage, source, Health.OverlapCenter(area.bounds, heroBody.bounds));
    }
}
