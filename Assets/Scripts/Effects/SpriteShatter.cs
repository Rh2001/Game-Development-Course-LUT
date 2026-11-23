using System.Collections.Generic;
using UnityEngine;

// Breaks a sprite into a grid of shards that burst outward, spin, fall and fade. The source renderer is left
// alone, so hide it yourself. Works on any sprite: shards are cut from the texture without reading its pixels.
public class SpriteShatter : MonoBehaviour
{
    private class Shard
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Vector2 velocity;
        public float spin;
    }

    private readonly List<Shard> shards = new List<Shard>();
    private float lifetime;
    private float gravity;
    private float age;

    public static SpriteShatter Spawn(SpriteRenderer source, int columns, int rows, float force, float lifetime, float gravity, Color tint)
    {
        Sprite sprite = source.sprite;
        if (sprite == null) return null;

        var shatter = new GameObject($"{source.name} Shatter").AddComponent<SpriteShatter>();
        shatter.lifetime = lifetime;
        shatter.gravity = gravity;

        float ppu = sprite.pixelsPerUnit;
        Rect area = VisiblePixels(sprite);
        Rect textureRect = sprite.textureRect;
        Vector2 trimOffset = sprite.textureRectOffset;
        Vector2 center = source.bounds.center;
        float cellWidth = area.width / columns;
        float cellHeight = area.height / rows;

        for (int column = 0; column < columns; column++)
        {
            for (int row = 0; row < rows; row++)
            {
                var cell = new Rect(area.x + column * cellWidth, area.y + row * cellHeight, cellWidth, cellHeight);
                if (!TryCut(cell, textureRect, trimOffset, out Rect cut, out cell)) continue;
                Sprite piece = Sprite.Create(sprite.texture, cut, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);

                Vector2 local = (cell.center - sprite.pivot) / ppu;
                if (source.flipX) local.x = -local.x;
                if (source.flipY) local.y = -local.y;
                Vector3 position = source.transform.TransformPoint(local);

                var shardObject = new GameObject("Shard");
                shardObject.transform.SetParent(shatter.transform, false);
                shardObject.transform.position = position;
                shardObject.transform.localScale = source.transform.lossyScale;

                var renderer = shardObject.AddComponent<SpriteRenderer>();
                renderer.sprite = piece;
                renderer.flipX = source.flipX;
                renderer.flipY = source.flipY;
                renderer.color = tint;
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder;
                renderer.sharedMaterial = source.sharedMaterial;

                Vector2 away = (Vector2)position - center;
                Vector2 direction = away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized;
                shatter.shards.Add(new Shard
                {
                    transform = shardObject.transform,
                    renderer = renderer,
                    velocity = (direction + Vector2.up * 0.6f) * force * Random.Range(0.5f, 1.2f),
                    spin = Random.Range(-540f, 540f),
                });
            }
        }
        return shatter;
    }

    // Turns a cell in the sprite's own pixel space into the matching area of its texture. Sprites with a tight mesh
    // or in an atlas only keep a trimmed part of their canvas on the texture (textureRect), starting textureRectOffset
    // into the sprite, so the cell is shifted by that offset and clipped to it. Returns false if nothing is left,
    // and gives back the clipped cell so the shard is placed where its pixels really are.
    private static bool TryCut(Rect cell, Rect textureRect, Vector2 trimOffset, out Rect cut, out Rect clippedCell)
    {
        float xMin = Mathf.Max(textureRect.xMin, textureRect.x + cell.xMin - trimOffset.x);
        float yMin = Mathf.Max(textureRect.yMin, textureRect.y + cell.yMin - trimOffset.y);
        float xMax = Mathf.Min(textureRect.xMax, textureRect.x + cell.xMax - trimOffset.x);
        float yMax = Mathf.Min(textureRect.yMax, textureRect.y + cell.yMax - trimOffset.y);

        cut = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        clippedCell = new Rect(cut.x - textureRect.x + trimOffset.x, cut.y - textureRect.y + trimOffset.y, cut.width, cut.height);
        return cut.width >= 1f && cut.height >= 1f;
    }

    // The pixel area the sprite actually draws, taken from its tight mesh, so empty canvas isn't cut into shards.
    private static Rect VisiblePixels(Sprite sprite)
    {
        Vector2[] vertices = sprite.vertices;
        if (vertices.Length == 0) return new Rect(0f, 0f, sprite.rect.width, sprite.rect.height);

        Vector2 min = vertices[0], max = vertices[0];
        foreach (Vector2 v in vertices)
        {
            min = Vector2.Min(min, v);
            max = Vector2.Max(max, v);
        }

        Vector2 pixelMin = Vector2.Max(Vector2.zero, min * sprite.pixelsPerUnit + sprite.pivot);
        Vector2 pixelMax = Vector2.Min(sprite.rect.size, max * sprite.pixelsPerUnit + sprite.pivot);
        return Rect.MinMaxRect(pixelMin.x, pixelMin.y, pixelMax.x, pixelMax.y);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        float alpha = Mathf.Clamp01(2f * (1f - age / lifetime));

        foreach (Shard shard in shards)
        {
            shard.velocity.y -= gravity * dt;
            shard.transform.position += (Vector3)(shard.velocity * dt);
            shard.transform.Rotate(0f, 0f, shard.spin * dt);
            Color color = shard.renderer.color;
            color.a = alpha;
            shard.renderer.color = color;
        }

        if (age >= lifetime) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        foreach (Shard shard in shards)
        {
            if (shard.renderer != null && shard.renderer.sprite != null) Destroy(shard.renderer.sprite);
        }
    }
}
