using UnityEngine;

// Leans a sprite under the character to match the slope they stand on, e.g. the water the priestess surfs on,
// while the character herself stays upright. Put it on a child of the hero, pivoted at their feet. It copies
// the hero's facing and damage flicker so it always matches the body.
[RequireComponent(typeof(SpriteRenderer))]
public class GroundTilt : MonoBehaviour
{
    [Tooltip("Furthest it leans, in degrees, so steep stairs don't tip it over.")]
    [SerializeField, Range(0f, 60f)] private float maxTilt = 35f;

    [Tooltip("How fast the lean follows the slope, in degrees per second.")]
    [SerializeField] private float tiltSpeed = 200f;

    private HeroController hero;
    private SpriteRenderer own;
    private SpriteRenderer body;
    private float angle;

    private void Awake()
    {
        own = GetComponent<SpriteRenderer>();
        hero = GetComponentInParent<HeroController>();
        if (hero != null) body = hero.GetComponent<SpriteRenderer>();
    }

    private void LateUpdate()
    {
        if (hero == null) return;

        if (body != null)
        {
            own.flipX = body.flipX;
            own.enabled = body.enabled;
        }

        float target = hero.IsGrounded ? Vector2.SignedAngle(Vector2.up, hero.GroundNormal) : 0f;
        target = Mathf.Clamp(target, -maxTilt, maxTilt);
        angle = Mathf.MoveTowardsAngle(angle, target, tiltSpeed * Time.deltaTime);
        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}
