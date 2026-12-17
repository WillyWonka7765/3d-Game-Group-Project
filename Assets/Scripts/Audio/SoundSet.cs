using System;
using UnityEngine;

/// <summary>A few versions of the same sound. Plays a different one each time so it doesn't repeat.</summary>
[Serializable]
public class SoundSet
{
    [SerializeField] AudioClip[] clips;
    [SerializeField, Range(0f, 1f)] float volume = 1f;
    [Tooltip("How much the pitch can drift up or down.")]
    [SerializeField, Range(0f, 0.3f)] float pitchDrift = 0.04f;

    public bool IsEmpty => clips == null || clips.Length == 0;

    int last = -1;

    public void Play(AudioSource source, float loudness = 1f, float pitch = 1f)
    {
        if (source == null || clips == null || clips.Length == 0) return;

        int pick = UnityEngine.Random.Range(0, clips.Length);
        if (pick == last) pick = (pick + 1) % clips.Length;
        last = pick;
        if (clips[pick] == null) return;

        source.pitch = pitch * UnityEngine.Random.Range(1f - pitchDrift, 1f + pitchDrift);
        source.PlayOneShot(clips[pick], volume * loudness);
    }
}
