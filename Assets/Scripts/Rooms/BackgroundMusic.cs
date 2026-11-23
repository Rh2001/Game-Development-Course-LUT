using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

// Plays a scene's background music: the track once from the very start, then a loop from Loop Start to Loop End
// forever. Two sources take turns on the audio clock, each scheduled to start exactly as the other ends, so the
// jump back is seamless. Put it on any object in the scene, e.g. the GameManager.
//
// Rooms with their own music, music triggers, the boss and the game over all fade "the scene's music", which is
// the scene's looping Play On Awake AudioSource. This sets up a silent one of those as a volume control and
// follows it, so all of that keeps working. Remove any other looping Play On Awake music source from the scene.
[DisallowMultipleComponent]
public class BackgroundMusic : MonoBehaviour
{
    [Tooltip("The track to play.")]
    [SerializeField] private AudioClip music;

    [Tooltip("Volume of the music.")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

    [Tooltip("Mixer group the music plays through. Left empty, the master group is used.")]
    [SerializeField] private AudioMixerGroup output;

    [Tooltip("Seconds into the track where each loop starts again, e.g. 63.95 for the beat at 1:04. Put it exactly on a beat so the jump lands in time.")]
    [SerializeField, Min(0f)] private float loopStart = 63.95f;

    [Tooltip("Seconds into the track where it jumps back to Loop Start, e.g. 239.95, the last beat before Shadows Lurk Within cuts off. It should be a whole number of bars after Loop Start. 0 uses the very end of the track.")]
    [SerializeField, Min(0f)] private float loopEnd = 239.95f;

    [Tooltip("Seconds the music takes to fade in when the scene starts. 0 starts it at full volume.")]
    [SerializeField, Min(0f)] private float fadeIn;

    private const double ScheduleLead = 0.1;

    private AudioSource first;
    private AudioSource second;
    private AudioSource fader;
    private AudioSource looping;
    private double loopStartsAt;
    private double loopLength;
    private int loopStartSample;
    private float fadeInTimer;
    private bool started;

    private void Awake()
    {
        AudioMixerGroup group = output != null ? output : VolumeSettings.MasterGroup;

        // The stand-in the rest of the game fades. It has no clip, so pausing or stopping it changes nothing.
        fader = gameObject.AddComponent<AudioSource>();
        fader.playOnAwake = true;
        fader.loop = true;
        fader.volume = 1f;
        fader.outputAudioMixerGroup = group;

        first = CreatePlayer(group);
        second = CreatePlayer(group);
    }

    private AudioSource CreatePlayer(AudioMixerGroup group)
    {
        var player = gameObject.AddComponent<AudioSource>();
        player.clip = music;
        player.playOnAwake = false;
        player.loop = false;
        player.volume = 0f;
        player.outputAudioMixerGroup = group;
        return player;
    }

    private IEnumerator Start()
    {
        if (music == null) yield break;

        music.LoadAudioData();
        while (music.loadState == AudioDataLoadState.Loading) yield return null;
        if (music.loadState != AudioDataLoadState.Loaded)
        {
            Debug.LogWarning($"{name}: couldn't load '{music.name}'.", this);
            yield break;
        }

        double rate = music.frequency;
        int endSample = loopEnd > 0f ? Mathf.Min(Mathf.RoundToInt(loopEnd * music.frequency), music.samples) : music.samples;
        loopStartSample = Mathf.Clamp(Mathf.RoundToInt(loopStart * music.frequency), 0, music.samples - 1);
        if (endSample <= loopStartSample)
        {
            Debug.LogWarning($"{name}: Loop End has to come after Loop Start, so the whole track loops instead.", this);
            loopStartSample = 0;
            endSample = music.samples;
        }
        loopLength = (endSample - loopStartSample) / rate;

        double begin = AudioSettings.dspTime + ScheduleLead;
        double firstLoop = begin + endSample / rate;
        first.timeSamples = 0;
        first.PlayScheduled(begin);
        first.SetScheduledEndTime(firstLoop);
        Schedule(second, firstLoop);

        started = true;
        ApplyVolume();
    }

    private void Schedule(AudioSource player, double at)
    {
        player.timeSamples = loopStartSample;
        player.PlayScheduled(at);
        player.SetScheduledEndTime(at + loopLength);
        looping = player;
        loopStartsAt = at;
    }

    // Unscaled time, so the music keeps playing and fading while the game is paused.
    private void Update()
    {
        if (!started) return;

        if (fadeInTimer < fadeIn) fadeInTimer += Time.unscaledDeltaTime;
        ApplyVolume();

        // Once a scheduled loop has started, the other source is free: queue it for the pass after.
        if (AudioSettings.dspTime >= loopStartsAt)
            Schedule(looping == first ? second : first, loopStartsAt + loopLength);
    }

    private void ApplyVolume()
    {
        float rise = fadeIn > 0f ? Mathf.Clamp01(fadeInTimer / fadeIn) : 1f;
        float level = volume * rise * (fader != null ? fader.volume : 1f);
        first.volume = level;
        second.volume = level;
    }

    private void OnDisable()
    {
        started = false;
        if (first != null) first.Stop();
        if (second != null) second.Stop();
    }
}
