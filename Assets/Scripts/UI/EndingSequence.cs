using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The closing scene: the conversation plays by itself (a button press moves a line along sooner), one of the two
// walks off the screen, then the picture slowly goes dark, the music fades out, and the credits roll.
public class EndingSequence : MonoBehaviour
{
    [SerializeField] private Dialogue conversation;
    [Tooltip("Seconds before the conversation starts.")]
    [SerializeField] private float startDelay = 2f;
    [Tooltip("Seconds after the last line before the fade begins.")]
    [SerializeField] private float pauseAfter = 1.5f;
    [Tooltip("Seconds the picture and the music take to fade out.")]
    [SerializeField] private float fadeTime = 4.5f;
    [Header("Walking off")]
    [Tooltip("Who walks off the screen once the talking is done. Leave empty for no one.")]
    [SerializeField] private Animator leaver;
    [Tooltip("Which way they walk: -1 left, 1 right.")]
    [SerializeField] private int leaveDirection = -1;
    [SerializeField] private float leaveSpeed = 3f;
    [Tooltip("Animator state played while they walk.")]
    [SerializeField] private string walkState = "Run";

    [Header("Ending")]
    [Tooltip("The scene's music, faded out with the picture.")]
    [SerializeField] private AudioSource music;
    [SerializeField] private string creditsScene = "Credits";

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(startDelay);

        if (conversation != null)
        {
            bool done = false;
            conversation.Play(() => done = true);
            while (!done) yield return null;
        }
        yield return new WaitForSeconds(pauseAfter);
        if (leaver != null) yield return WalkOff();

        // Slowly to black, the music with it.
        var canvas = new GameObject("Ending Fade").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var black = new GameObject("Black").AddComponent<Image>();
        black.transform.SetParent(canvas.transform, false);
        black.rectTransform.anchorMin = Vector2.zero; black.rectTransform.anchorMax = Vector2.one;
        black.rectTransform.offsetMin = Vector2.zero; black.rectTransform.offsetMax = Vector2.zero;
        black.raycastTarget = false;
        float startVolume = music != null ? music.volume : 0f;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            float k = t / fadeTime;
            black.color = new Color(0f, 0f, 0f, k);
            if (music != null) music.volume = Mathf.Lerp(startVolume, 0f, k);
            yield return null;
        }
        black.color = Color.black;
        if (music != null) music.Stop();
        yield return new WaitForSeconds(0.5f);

        SceneManager.LoadScene(creditsScene);
    }

    // Turns and walks until well past the edge of the view.
    private IEnumerator WalkOff()
    {
        var sprite = leaver.GetComponent<SpriteRenderer>();
        if (sprite != null) sprite.flipX = leaveDirection < 0;
        leaver.Play(walkState, 0, 0f);
        Camera cam = Camera.main;
        for (float t = 0f; t < 12f; t += Time.deltaTime)
        {
            leaver.transform.position += new Vector3(leaveDirection * leaveSpeed * Time.deltaTime, 0f, 0f);
            if (cam != null && sprite != null)
            {
                float edge = cam.transform.position.x + leaveDirection * cam.orthographicSize * cam.aspect;
                bool gone = leaveDirection < 0 ? sprite.bounds.max.x < edge : sprite.bounds.min.x > edge;
                if (gone) break;
            }
            yield return null;
        }
        leaver.gameObject.SetActive(false);
    }
}
