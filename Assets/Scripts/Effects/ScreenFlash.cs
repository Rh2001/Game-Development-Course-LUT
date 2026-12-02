using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Briefly tints the whole screen, e.g. darkening it when a boss enters a new phase: it rises to its strongest
// quickly, holds, then fades away. Runs on unscaled time, so a pause doesn't leave the screen tinted.
public class ScreenFlash : MonoBehaviour
{
    // Above the game and the HUD, below the scene-change fade.
    private const int SortingOrder = 1000;

    private static ScreenFlash instance;

    private Image overlay;
    private Coroutine running;

    public static void Play(Color color, float strength, float rise = 0.08f, float hold = 0.15f, float fade = 0.6f)
    {
        if (instance == null) instance = Create();
        if (instance.running != null) instance.StopCoroutine(instance.running);
        instance.running = instance.StartCoroutine(instance.Flash(color, Mathf.Clamp01(strength), rise, hold, fade));
    }

    private static ScreenFlash Create()
    {
        var root = new GameObject("Screen Flash");
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        var image = new GameObject("Overlay", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)image.transform;
        rect.SetParent(root.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var flash = root.AddComponent<ScreenFlash>();
        flash.overlay = image.GetComponent<Image>();
        flash.overlay.raycastTarget = false;
        flash.overlay.enabled = false;
        return flash;
    }

    private IEnumerator Flash(Color color, float strength, float rise, float hold, float fade)
    {
        overlay.enabled = true;
        for (float t = 0f; t < rise; t += Time.unscaledDeltaTime)
        {
            SetAlpha(color, strength * t / rise);
            yield return null;
        }

        SetAlpha(color, strength);
        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime) yield return null;

        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            SetAlpha(color, strength * (1f - t / fade));
            yield return null;
        }

        overlay.enabled = false;
        running = null;
    }

    private void SetAlpha(Color color, float alpha)
    {
        color.a = alpha;
        overlay.color = color;
    }
}
