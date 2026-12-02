using UnityEngine;

// A lever that opens a sliding gate for good. It's put up once and then stays up; the gate remembers being opened
// (its Save Id), so the lever shows up again after loading.
public class GateLever : Lever
{
    [SerializeField] private SlidingGate gate;
    [Tooltip("The lever before it's pulled.")]
    [SerializeField] private Sprite downSprite;
    [Tooltip("The lever put up, once the gate is open.")]
    [SerializeField] private Sprite upSprite;

    protected override bool CanPull => gate != null && !gate.IsOpen;
    protected override bool Finished => gate != null && gate.IsOpen;
    protected override Sprite RestingSprite => gate != null && gate.IsOpen ? upSprite : downSprite;

    protected override void Pull() => gate.Open();
}
