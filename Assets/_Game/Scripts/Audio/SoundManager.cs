using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public sealed class SoundManager : MonoBehaviour
{
    private const string MusicVolumeKey = "MusicVolume";
    private const int MaxSfxSources = 16;
    private static SoundManager active;

    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private AudioSource sfxSourcePrefab;

    private readonly List<AudioSource> sfxSources = new List<AudioSource>();
    private AudioMixerGroup sfxGroup;

    private void Awake()
    {
        if (!audioMixer) return;

        var groups = audioMixer.FindMatchingGroups("Master/SFX");
        if (groups.Length > 0) sfxGroup = groups[0];
        active = this;
    }

    public static void PlaySfx(AudioClip[] clips, Vector3? position = null, bool allowOverflow = false)
    {
        if (!active || !active.sfxGroup || clips == null || clips.Length == 0) return;

        int start = Random.Range(0, clips.Length);
        for (int i = 0; i < clips.Length; i++)
        {
            AudioClip clip = clips[(start + i) % clips.Length];
            if (!clip) continue;

            active.PlayClip(clip, position, allowOverflow);
            return;
        }
    }

    private void PlayClip(AudioClip clip, Vector3? position, bool allowOverflow)
    {
        foreach (AudioSource source in sfxSources)
        {
            if (source.isPlaying) continue;

            PlayOn(source, clip, position);
            return;
        }
        if (!sfxSourcePrefab || (sfxSources.Count >= MaxSfxSources && !allowOverflow)) return;

        AudioSource newSource = Instantiate(sfxSourcePrefab, transform);
        newSource.outputAudioMixerGroup = sfxGroup;
        sfxSources.Add(newSource);
        PlayOn(newSource, clip, position);
    }

    private static void PlayOn(AudioSource source, AudioClip clip, Vector3? position)
    {
        source.spatialBlend = position.HasValue ? 0.8f : 0f;
        if (position.HasValue) source.transform.position = position.Value;
        source.clip = clip;
        source.Play();
    }

    public int GetMusicVolume(int defaultValue = 100)
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(MusicVolumeKey, defaultValue), 0, 100);
    }

    public void SetMusicVolume(int percent)
    {
        percent = Mathf.Clamp(percent, 0, 100);
        PlayerPrefs.SetInt(MusicVolumeKey, percent);
        ApplyMusicVolume(percent);
    }

    public void ApplyMusicVolume(int percent)
    {
        float level = Mathf.Clamp01(percent / 100f);
        audioMixer.SetFloat(MusicVolumeKey, level == 0f ? -80f : 20f * Mathf.Log10(level));
    }

    public void SaveSettings() => PlayerPrefs.Save();

    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveSettings();
    }

    private void OnDestroy()
    {
        if (active == this) active = null;
    }
}
