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

    // Hero colliders inside the trigger; the hero can have more than one (e.g. a crouching box).
    private int heroInside;

    private void Awake()
    {
        interact = InputSystem.actions.FindAction("Player/Interact", true);
        area = GetComponent<Collider2D>();
        bubble = gameObject.AddComponent<SpeechBubble>();
    }

    private void Start()
    {
        bubble.Configure(BubbleOffset(), fontSize);
        bubble.Prewarm(KeyLabel());
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsHero(other)) return;

        heroInside++;
        ShowPrompt();
    }

    // Brings the prompt back after something else used the bubble, e.g. a conversation, while the hero stayed.
    public void ShowAgainIfHeroInside()
    {
        if (heroInside > 0 && isActiveAndEnabled) ShowPrompt();
    }

    private void ShowPrompt()
    {
        bubble.Configure(BubbleOffset(), fontSize);
        bubble.Show(KeyLabel(), this);
    }

    // Centred above the collider rather than the object's pivot, which can sit well off to the side.
    private Vector2 BubbleOffset()
    {
        Bounds bounds = area.bounds;
        Vector3 scale = transform.lossyScale;
        return new Vector2(
            (bounds.center.x - transform.position.x) / scale.x,
            (bounds.max.y - transform.position.y + heightAboveCollider) / scale.y);
    }

    private string KeyLabel()
    {
        return interact.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"));
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!IsHero(other)) return;

        heroInside = Mathf.Max(0, heroInside - 1);
        if (heroInside == 0) bubble.Hide();
    }

    private static bool IsHero(Collider2D other)
    {
        return other.attachedRigidbody != null && other.attachedRigidbody.GetComponent<HeroController>() != null;
    }
}
