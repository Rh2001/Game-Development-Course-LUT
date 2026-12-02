using Unity.Cinemachine;
using UnityEngine;

// Raises the camera's aim while the hero is going up (climbing stairs or slopes, or landing on higher ground),
// so more of what's above comes into view, and lets it settle back to the normal framing once they're on the
// level again. Jumps that come back down, flat ground and going down don't move it.
// Put it on the CinemachineCamera next to its Position Composer.
[RequireComponent(typeof(CinemachinePositionComposer))]
public class CameraClimbLift : MonoBehaviour
{
    [Tooltip("How much higher the camera aims while the hero is climbing, in units.")]
    [SerializeField] private float lift = 2.5f;

    [Tooltip("Seconds the lift stays after the hero last went up.")]
    [SerializeField] private float holdTime = 0.8f;

    [Tooltip("How fast the camera rises into the lift, in units per second.")]
    [SerializeField] private float riseSpeed = 5f;

    [Tooltip("How fast it settles back down once the climb is over, in units per second.")]
    [SerializeField] private float settleSpeed = 2.5f;

    [Tooltip("Standing this much higher than the lowest ground since the last climb counts as having gone up, in units.")]
    [SerializeField] private float stepUp = 0.25f;

    [Tooltip("Standing this much lower than the last ground counts as having gone down.")]
    [SerializeField] private float stepDown = 0.5f;

    private CinemachineCamera cinemachineCamera;
    private CinemachinePositionComposer composer;
    private float baseOffset;
    private float current;
    private float lastGroundY;
    private float climbedAt = float.NegativeInfinity;
    private Transform trackedHero;
    private HeroController hero;
    private Rigidbody2D heroBody;
    private int groundedFrames;

    // Faster than any walk up a slope (about 7 at the steepest), slower than a jump taking off (about 16).
    private const float maxClimbSpeed = 8f;

    private void Awake()
    {
        cinemachineCamera = GetComponent<CinemachineCamera>();
        composer = GetComponent<CinemachinePositionComposer>();
        baseOffset = composer.TargetOffset.y;
    }

    private void OnDisable()
    {
        current = 0f;
        Apply();
    }

    private void LateUpdate()
    {
        // The hero can be swapped for another character, which the camera then follows instead.
        Transform followed = cinemachineCamera != null ? cinemachineCamera.Follow : null;
        if (followed != trackedHero)
        {
            trackedHero = followed;
            hero = followed != null ? followed.GetComponent<HeroController>() : null;
            heroBody = hero != null ? hero.GetComponent<Rigidbody2D>() : null;
            if (hero != null) lastGroundY = hero.transform.position.y;
            climbedAt = float.NegativeInfinity;
        }

        // Measured from the lowest ground since the last climb, so a slow walk up a gentle slope adds up too.
        // The first frames of a jump still count as grounded while the hero shoots up, so those are skipped:
        // it has to be ground stood on for a couple of frames, without rising faster than walking up a slope.
        bool standing = hero != null && hero.IsGrounded && (heroBody == null || heroBody.linearVelocity.y <= maxClimbSpeed);
        groundedFrames = standing ? groundedFrames + 1 : 0;
        if (groundedFrames >= 2)
        {
            float y = hero.transform.position.y;
            if (y > lastGroundY + stepUp)
            {
                climbedAt = Time.time;
                lastGroundY = y;
            }
            else if (y < lastGroundY)
            {
                if (lastGroundY - y > stepDown) climbedAt = float.NegativeInfinity;
                lastGroundY = y;
            }
        }

        float target = Time.time - climbedAt <= holdTime ? lift : 0f;
        float speed = target > current ? riseSpeed : settleSpeed;
        current = Mathf.MoveTowards(current, target, speed * Time.deltaTime);
        Apply();
    }

    private void Apply()
    {
        if (composer == null) return;
        Vector3 offset = composer.TargetOffset;
        offset.y = baseOffset + current;
        composer.TargetOffset = offset;
    }
}
