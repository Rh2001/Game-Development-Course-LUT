using UnityEngine;

// Plays a clip from its very start once, then repeats Loop Start..Loop End (in samples) forever with no gap: two
// AudioSources take turns on the audio clock, each scheduled to start exactly as the other ends. Update has to be
// called every frame so the free source gets queued for the pass after next.
//
// The audio clock keeps running while the sources are paused (the pause menu pauses all audio), which would leave
// every scheduled start and end in the past by the time they resume: the queued pass would jump in over the one
// that was playing and cut it short. So while audio is paused, or while held, the loop notes where it was, stops,
// and starts again from that spot afterwards with a fresh schedule.
//
// Browsers don't keep to the scheduled starts and ends, so the two passes ended up playing over each other. In web
// builds only the first source plays, and is moved back to Loop Start whenever it reaches Loop End: within a frame of
// the right spot rather than to the sample, but it can never double up.
public class SeamlessLoop
{
    private const double ResumeLead = 0.05;

    private static bool OneSource => Application.platform == RuntimePlatform.WebGLPlayer;

    // One-source mode: where it was last frame, to tell running off the end of the clip from not having started yet.
    private int lastSample;

    public AudioSource First { get; }
    public AudioSource Second { get; }
    public int LoopStart { get; }
    public int LoopEnd { get; }

    // The pass playing now (or about to, within the lead), and the one queued to follow it.
    private double currentStartsAt;
    private int currentFromSample;
    private AudioSource queued;
    private double queuedStartsAt;

    private bool playing;
    private bool held;
    private bool holdRequested;
    private int heldSample;

    private int Frequency => First.clip.frequency;
    private double LoopLength => (LoopEnd - LoopStart) / (double)Frequency;

    public SeamlessLoop(AudioSource first, AudioSource second, int loopStart, int loopEnd)
    {
        First = first;
        Second = second;
        LoopStart = loopStart;
        LoopEnd = loopEnd;
        First.loop = false;
        Second.loop = false;
    }

    public float Volume
    {
        set
        {
            First.volume = value;
            Second.volume = value;
        }
    }

    // Starts 'lead' seconds from now: the first source plays from the very start (intro included) up to the loop
    // end, and from then on the two alternate playing just the loop.
    public void Play(double lead)
    {
        holdRequested = false;
        if (OneSource)
        {
            Second.Stop();
            First.Stop();
            First.Play();
            First.timeSamples = 0;
            lastSample = 0;
            playing = true;
            held = false;
            return;
        }
        PlayFrom(0, lead);
    }

    // Stops the music where it is, e.g. while something else plays over it, until Release carries on from there.
    public void Hold()
    {
        holdRequested = true;
    }

    public void Release()
    {
        holdRequested = false;
    }

    public void Update()
    {
        if (!playing) return;
        if (OneSource)
        {
            UpdateOneSource();
            return;
        }

        bool wantHeld = holdRequested || AudioListener.pause;
        if (wantHeld)
        {
            if (!held) StopAndRemember();
            return;
        }
        if (held)
        {
            held = false;
            PlayFrom(heldSample, ResumeLead);
            return;
        }

        // Once the queued pass has started, the other source is free again: queue it for the following pass.
        if (AudioSettings.dspTime < queuedStartsAt) return;
        currentStartsAt = queuedStartsAt;
        currentFromSample = LoopStart;
        Schedule(queued == First ? Second : First, currentStartsAt + LoopLength);
    }

    // Pausing the source keeps its place, so here holding is just a pause, and the pause menu needs nothing.
    private void UpdateOneSource()
    {
        if (holdRequested)
        {
            if (!held) First.Pause();
            held = true;
            return;
        }
        if (held)
        {
            First.UnPause();
            held = false;
        }
        if (AudioListener.pause) return;

        int sample = First.timeSamples;
        int length = LoopEnd - LoopStart;
        if (sample >= LoopEnd)
        {
            First.timeSamples = LoopStart + (sample - LoopEnd) % length;
            sample = First.timeSamples;
        }
        else if (!First.isPlaying && lastSample >= LoopEnd - Frequency)
        {
            // Ran off the end of the clip between two frames: carry on from the loop start.
            First.Play();
            First.timeSamples = LoopStart;
            sample = LoopStart;
        }
        lastSample = sample;
    }

    public void Stop()
    {
        playing = false;
        held = false;
        if (First != null) First.Stop();
        if (Second != null) Second.Stop();
    }

    private void PlayFrom(int sample, double lead)
    {
        sample = Mathf.Clamp(sample, 0, LoopEnd - 1);
        First.Stop();
        Second.Stop();

        double begin = AudioSettings.dspTime + lead;
        double passEnd = begin + (LoopEnd - sample) / (double)Frequency;
        First.timeSamples = sample;
        First.PlayScheduled(begin);
        First.SetScheduledEndTime(passEnd);
        currentStartsAt = begin;
        currentFromSample = sample;

        Schedule(Second, passEnd);
        playing = true;
        held = false;
    }

    private void Schedule(AudioSource player, double at)
    {
        player.timeSamples = LoopStart;
        player.PlayScheduled(at);
        player.SetScheduledEndTime(at + LoopLength);
        queued = player;
        queuedStartsAt = at;
    }

    private void StopAndRemember()
    {
        heldSample = PlayingSample();
        held = true;
        First.Stop();
        Second.Stop();
    }

    // Where in the clip the music is: worked out from the schedule, since a paused source's position isn't reliable.
    private int PlayingSample()
    {
        double now = AudioSettings.dspTime;
        if (now >= queuedStartsAt)
            return LoopStart + (int)((now - queuedStartsAt) * Frequency) % (LoopEnd - LoopStart);
        if (now <= currentStartsAt) return currentFromSample;
        return Mathf.Min(currentFromSample + (int)((now - currentStartsAt) * Frequency), LoopEnd - 1);
    }
}
