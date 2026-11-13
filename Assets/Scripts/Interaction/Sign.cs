using UnityEngine;

[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class Sign : MonoBehaviour, IInteractable
{
    [SerializeField, TextArea(2, 5)] private string[] pages = { "Write the sign's text here." };

    private SpeechBubble bubble;
    private int page;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out InteractionPrompt _)) gameObject.AddComponent<InteractionPrompt>();
    }

    private void Start()
    {
        var hero = FindFirstObjectByType<HeroController>();
        if (hero != null && pages.Length > 0)
            BubbleFor(hero).Prewarm(string.Join("\n", pages));
    }

    private static SpeechBubble BubbleFor(HeroController hero)
    {
        var existing = hero.GetComponent<SpeechBubble>();
        return existing != null ? existing : hero.gameObject.AddComponent<SpeechBubble>();
    }

    public void Interact(HeroController hero)
    {
        if (pages.Length == 0) return;

        bubble = BubbleFor(hero);

        bool alreadyReading = bubble.IsShowing && bubble.Owner == this;
        if (!alreadyReading)
        {
            page = 0;
        }
        else if (++page >= pages.Length)
        {
            bubble.Hide();
            return;
        }

        bubble.Show(pages[page], this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (bubble == null || bubble.Owner != this) return;

        if (other.attachedRigidbody != null && other.attachedRigidbody.gameObject == bubble.gameObject)
            bubble.Hide();
    }
}
