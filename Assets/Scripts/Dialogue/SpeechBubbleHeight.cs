using UnityEngine;

// Raises (or lowers) the speech bubbles this character's dialogue lines appear in, on top of the usual gap
// above their head. For characters whose art makes the bubble sit too low, e.g. tall hats or hair.
public class SpeechBubbleHeight : MonoBehaviour
{
    [Tooltip("Extra height for this character's dialogue bubbles, in units.")]
    [SerializeField] private float extraHeight = 0.5f;

    public float ExtraHeight => extraHeight;
}
