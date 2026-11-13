using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ScreenFader : MonoBehaviour
{
    private const float DefaultDuration = 0.6f;

    private static ScreenFader instance;

    private CanvasGroup group;
    private bool busy;

    public static bool IsBusy => instance != null && instance.busy;

    private static ScreenFader Instance
    {
        get
        {
            if (instance == null) Create();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    public static void LoadScene(string sceneName, float duration = DefaultDuration)
    {
        if (IsBusy) return;
        Instance.StartCoroutine(Instance.FadeAndLoad(sceneName, duration));
    }

    public static bool FadeAndRun(System.Action whileBlack, System.Action onComplete = null, float duration = DefaultDuration)
    {
        if (IsBusy) return false;
        Instance.StartCoroutine(Instance.FadeRoutine(whileBlack, onComplete, duration));
        return true;
    }

    private static void Create()
    {
        var root = new GameObject("ScreenFader");
        DontDestroyOnLoad(root);

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        root.AddComponent<GraphicRaycaster>();

        var group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        var black = new GameObject("Black", typeof(RectTransform), typeof(Image));
        black.transform.SetParent(root.transform, false);
        var rect = (RectTransform)black.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        black.GetComponent<Image>().color = Color.black;

        instance = root.AddComponent<ScreenFader>();
        instance.group = group;
    }

    private IEnumerator FadeAndLoad(string sceneName, float duration)
    {
        busy = true;
        group.blocksRaycasts = true;

        yield return Fade(1f, duration, true);

        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
        while (!load.isDone) yield return null;
        yield return null;

        yield return Fade(0f, duration, true);

        group.blocksRaycasts = false;
        busy = false;
    }

    private IEnumerator FadeRoutine(System.Action whileBlack, System.Action onComplete, float duration)
    {
        busy = true;
        group.blocksRaycasts = true;

        yield return Fade(1f, duration, false);

        whileBlack?.Invoke();
        yield return null;

        yield return Fade(0f, duration, false);

        group.blocksRaycasts = false;
        busy = false;
        onComplete?.Invoke();
    }

    private IEnumerator Fade(float target, float duration, bool fadeAudio)
    {
        float startAlpha = group.alpha;
        float startVolume = AudioListener.volume;
        float targetVolume = 1f - target;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            group.alpha = Mathf.Lerp(startAlpha, target, t);
            if (fadeAudio) AudioListener.volume = Mathf.Lerp(startVolume, targetVolume, t);
            yield return null;
        }

        group.alpha = target;
        if (fadeAudio) AudioListener.volume = targetVolume;
    }
}
