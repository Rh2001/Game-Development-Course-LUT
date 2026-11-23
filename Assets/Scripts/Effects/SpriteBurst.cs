using UnityEngine;

// Plays a list of sprites once, then removes itself. Used for one-off effects like flame bursts.
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteBurst : MonoBehaviour
{
    private Sprite[] frames;
    private float framesPerSecond;
    private float age;
    private SpriteRenderer spriteRenderer;

    public static SpriteBurst Spawn(Sprite[] frames, float framesPerSecond, Vector3 position, float scale, bool flipX, string sortingLayer, int sortingOrder)
    {
        var burst = new GameObject("Sprite Burst").AddComponent<SpriteBurst>();
        burst.transform.position = position;
        burst.transform.localScale = new Vector3(scale, scale, 1f);
        burst.frames = frames;
        burst.framesPerSecond = framesPerSecond;

        burst.spriteRenderer = burst.GetComponent<SpriteRenderer>();
        burst.spriteRenderer.sprite = frames[0];
        burst.spriteRenderer.flipX = flipX;
        burst.spriteRenderer.sortingLayerName = sortingLayer;
        burst.spriteRenderer.sortingOrder = sortingOrder;
        return burst;
    }

    private void Update()
    {
        age += Time.deltaTime;
        int frame = Mathf.FloorToInt(age * framesPerSecond);
        if (frame >= frames.Length)
        {
            Destroy(gameObject);
            return;
        }
        spriteRenderer.sprite = frames[frame];
    }
}
