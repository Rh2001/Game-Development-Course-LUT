using UnityEngine;

// A lever that raises and lowers a drawbridge.
public class DrawbridgeLever : Lever
{
    [Tooltip("The drawbridge this lever raises and lowers.")]
    [SerializeField] private Drawbridge bridge;

    [Tooltip("The lever while the bridge is up or going up.")]
    [SerializeField] private Sprite raisedSprite;

    [Tooltip("The lever while the bridge is down or going down.")]
    [SerializeField] private Sprite loweredSprite;

    [Tooltip("The lever can only lower the bridge.")]
    [SerializeField] private bool lowerOnly;

    protected override bool CanPull => bridge != null && !bridge.IsMoving && !Finished;
    protected override bool Finished => lowerOnly && bridge != null && bridge.IsLowered;
    protected override Sprite RestingSprite => bridge == null ? null : bridge.IsLowered ? loweredSprite : raisedSprite;

    protected override void Awake()
    {
        base.Awake();
        if (bridge == null) bridge = NearestBridge();
    }

    protected override void Pull() => bridge.Toggle();

    private Drawbridge NearestBridge()
    {
        Drawbridge nearest = null;
        float best = float.MaxValue;
        foreach (Drawbridge candidate in FindObjectsByType<Drawbridge>(FindObjectsSortMode.None))
        {
            float distance = (candidate.transform.position - transform.position).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            nearest = candidate;
        }
        return nearest;
    }
}
