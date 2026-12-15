using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class BackgroundMusic : MonoBehaviour
{
    [SerializeField] private AudioClip[] tracks = System.Array.Empty<AudioClip>();
    [SerializeField, Range(0, 100)] private int volume = 100;
    [SerializeField] private SoundManager sound;

    private AudioSource source;
    private readonly List<AudioClip> playlist = new List<AudioClip>();
    private int nextTrack;
    private int appliedVolume;

    private void Start()
    {
        source = GetComponent<AudioSource>();
        source.loop = false;
        if (sound)
        {
            volume = sound.GetMusicVolume(volume);
            sound.ApplyMusicVolume(volume);
        }
        appliedVolume = volume;

        foreach (AudioClip clip in tracks)
        {
            if (clip) playlist.Add(clip);
        }
        nextTrack = playlist.Count;
    }

    private void Update()
    {
        if (sound && appliedVolume != volume)
        {
            sound.ApplyMusicVolume(volume);
            appliedVolume = volume;
        }
        if (playlist.Count > 0 && !AudioListener.pause && !source.isPlaying)
        {
            if (nextTrack == playlist.Count) Shuffle();
            source.clip = playlist[nextTrack];
            nextTrack++;
            source.Play();
        }
    }

    private void Shuffle()
    {
        for (int i = playlist.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);
            AudioClip clip = playlist[i];
            playlist[i] = playlist[randomIndex];
            playlist[randomIndex] = clip;
        }

        // Если есть другой трек, не повторяем последний трек предыдущего круга.
        if (playlist[0] == source.clip)
        {
            for (int i = 1; i < playlist.Count; i++)
            {
                if (playlist[i] == source.clip) continue;
                AudioClip firstClip = playlist[0];
                playlist[0] = playlist[i];
                playlist[i] = firstClip;
                break;
            }
        }
        nextTrack = 0;
    }

}
