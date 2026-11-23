using UnityEngine;

[RequireComponent(typeof(SpriteRenderer), typeof(Animator))]
public class PickupSparkle : MonoBehaviour
{
    [Tooltip("Shortest wait between sparkles, in seconds.")]
    [SerializeField] private float minDelay = 0.4f;

    [Tooltip("Longest wait between sparkles, in seconds.")]
    [SerializeField] private float maxDelay = 1.6f;

    [Tooltip("How far each sparkle can land from this object's starting spot, in units (half width, half height).")]
    [SerializeField] private Vector2 area = new Vector2(0.35f, 0.6f);

    private Animator animator;
    private Vector3 origin;
    private float clipLength;
    private float nextSparkle;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        origin = transform.localPosition;

        AnimationClip[] clips = animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.animationClips : null;
        clipLength = clips != null && clips.Length > 0 ? clips[0].length : 0.5f;
        nextSparkle = Time.time + clipLength + Random.Range(minDelay, maxDelay);
    }

    private void Update()
    {
        if (Time.time < nextSparkle) return;

        transform.localPosition = origin + new Vector3(Random.Range(-area.x, area.x), Random.Range(-area.y, area.y), 0f);
        animator.Play(0, 0, 0f);
        nextSparkle = Time.time + clipLength + Random.Range(minDelay, maxDelay);
    }
}
