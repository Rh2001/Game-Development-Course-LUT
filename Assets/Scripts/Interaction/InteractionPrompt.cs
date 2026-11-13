using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public class InteractionPrompt : MonoBehaviour
{
    [SerializeField] private float heightAboveCollider = 0.6f;
    [SerializeField] private float fontSize = 3.5f;

    private SpeechBubble bubble;
    private Collider2D area;
    private InputAction interact;

    private void Awake()
    {
        interact = InputSystem.actions.FindAction("Player/Interact", true);
        area = GetComponent<Collider2D>();
        bubble = gameObject.AddComponent<SpeechBubble>();
    }

    private void Start()
    {
        bubble.Configure(new Vector2(0f, TopOffset()), fontSize);
        bubble.Prewarm(KeyLabel());
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsHero(other)) return;

        bubble.Configure(new Vector2(0f, TopOffset()), fontSize);
        bubble.Show(KeyLabel(), this);
    }

    private float TopOffset()
    {
        return (area.bounds.max.y - transform.position.y + heightAboveCollider) / transform.lossyScale.y;
    }

    private string KeyLabel()
    {
        return interact.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"));
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (IsHero(other))
            bubble.Hide();
    }

    private static bool IsHero(Collider2D other)
    {
        return other.attachedRigidbody != null && other.attachedRigidbody.GetComponent<HeroController>() != null;
    }
}
