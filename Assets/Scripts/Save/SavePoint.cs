using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class SavePoint : MonoBehaviour, IInteractable
{
    [SerializeField] private int slot;
    [SerializeField] private bool restoreHero = true;
    [SerializeField] private UnityEvent onSaved;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out InteractionPrompt _)) gameObject.AddComponent<InteractionPrompt>();
    }

    public void Interact(HeroController hero)
    {
        if (restoreHero)
        {
            hero.Stats.Health.Heal(hero.Stats.MaxHealth);
            hero.Stats.RestoreMana(hero.Stats.MaxMana);
        }

        if (SaveSystem.SaveGame(slot))
            onSaved?.Invoke();
    }
}
