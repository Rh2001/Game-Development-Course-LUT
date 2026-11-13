using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class FadeIn : MonoBehaviour
{
    [SerializeField] private Image fadeImage;
    [SerializeField] private float fadeDuration = 1f;
    [SerializeField] private float startDelay = 0f;
    [SerializeField] private bool disableWhenDone = true;

    void Start()
    {
        if (fadeImage == null)
        {
            Debug.LogWarning($"{name}: No fade image assigned on FadeIn.", this);
            return;
        }

        StartCoroutine(FadeOut());
    }

    private IEnumerator FadeOut()
    {
        Color color = fadeImage.color;
        float startAlpha = color.a;

        fadeImage.gameObject.SetActive(true);

        if (startDelay > 0f)
            yield return new WaitForSecondsRealtime(startDelay);

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            color.a = Mathf.Lerp(startAlpha, 0f, elapsed / fadeDuration);
            fadeImage.color = color;
            yield return null;
        }

        color.a = 0f;
        fadeImage.color = color;
        fadeImage.raycastTarget = false;

        if (disableWhenDone)
            fadeImage.gameObject.SetActive(false);
    }
}
