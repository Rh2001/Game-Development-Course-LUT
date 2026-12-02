using UnityEngine;

// Fades a sprite out and removes it, e.g. an afterimage.
public class FadeAway : MonoBehaviour
{
    private SpriteRenderer sprite;
    private float time, age;
    private Color start;

    public void Begin(float seconds)
    {
        sprite = GetComponent<SpriteRenderer>();
        time = seconds; start = sprite.color;
    }

    private void Update()
    {
        if (sprite == null) return;
        age += Time.deltaTime;
        sprite.color = new Color(start.r, start.g, start.b, start.a * (1f - age / time));
        if (age >= time) Destroy(gameObject);
    }
}
