using System.Collections;
using UnityEngine;

public class FadeInSequence : MonoBehaviour
{
    [SerializeField] private RectTransform[] items;
    [SerializeField] private float fadeDuration = 0.6f;
    [SerializeField] private float delayBetween = 0.25f;
    [SerializeField] private float startDelay = 1.5f;

    private CanvasGroup[] groups;

    private void Awake()
    {
        if (items == null || items.Length == 0)
        {
            items = new RectTransform[transform.childCount];
            for (int i = 0; i < items.Length; i++)
                items[i] = (RectTransform)transform.GetChild(i);
        }

        groups = new CanvasGroup[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null) continue;

            groups[i] = items[i].GetComponent<CanvasGroup>();
            if (groups[i] == null)
                groups[i] = items[i].gameObject.AddComponent<CanvasGroup>();

            groups[i].alpha = 0f;
        }
    }

    private void Start()
    {
        StartCoroutine(Play());
    }

    private void OnDisable()
    {
        foreach (CanvasGroup group in groups)
        {
            if (group != null) group.alpha = 1f;
        }
    }

    private IEnumerator Play()
    {
        if (startDelay > 0f)
            yield return new WaitForSecondsRealtime(startDelay);

        foreach (CanvasGroup group in groups)
        {
            if (group == null) continue;

            StartCoroutine(Fade(group));
            yield return new WaitForSecondsRealtime(delayBetween);
        }
    }

    private IEnumerator Fade(CanvasGroup group)
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(elapsed / fadeDuration);
            yield return null;
        }

        group.alpha = 1f;
    }
}
