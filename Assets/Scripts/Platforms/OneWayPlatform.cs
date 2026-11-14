using UnityEngine;

[RequireComponent(typeof(PlatformEffector2D))]
public class OneWayPlatform : MonoBehaviour
{
    private const float SurfaceTolerance = 0.05f;

    private void Reset()
    {
        if (!TryGetComponent<Collider2D>(out _)) gameObject.AddComponent<BoxCollider2D>();

        var effector = GetComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.useOneWayGrouping = true;
        effector.surfaceArc = 160f;
        effector.useSideFriction = false;
        effector.useSideBounce = false;

        UseEffector();
    }

    private void Awake()
    {
        UseEffector();
    }

    private void UseEffector()
    {
        foreach (Collider2D platformCollider in GetComponents<Collider2D>())
        {
            if (platformCollider.compositeOperation == Collider2D.CompositeOperation.None)
                platformCollider.usedByEffector = true;
        }
    }

    public static bool IsOneWay(Collider2D collider)
    {
        return collider.usedByEffector
            && collider.TryGetComponent(out PlatformEffector2D effector)
            && effector.isActiveAndEnabled
            && effector.useOneWay;
    }

    // Physics queries ignore effectors, so a ground cast also hits a one-way platform while the caster
    // is jumping up through it (the cast starts out overlapping the platform). In that case it only
    // counts as ground if the platform's top surface is right at the caster's feet.
    public static bool CanStandOn(RaycastHit2D hit, Collider2D caster)
    {
        if (hit.distance > 0f || !IsOneWay(hit.collider)) return true;

        Bounds platform = hit.collider.bounds;
        Bounds self = caster.bounds;
        var feet = new Vector2(Mathf.Clamp(self.center.x, platform.min.x + 0.01f, platform.max.x - 0.01f), self.min.y);

        return hit.collider.OverlapPoint(feet + Vector2.down * SurfaceTolerance)
            && !hit.collider.OverlapPoint(feet + Vector2.up * SurfaceTolerance);
    }
}
