using UnityEngine;

public sealed class MenuManager : MonoBehaviour
{
    [SerializeField] private UIManager ui;
    [SerializeField] private SceneLoadManager scenes;
    [SerializeField] private SoundManager sound;
    [SerializeField] private PauseMenu pauseMenu;

    private void Start()
    {
        if (pauseMenu) return;

        int volume = sound.GetMusicVolume();
        sound.ApplyMusicVolume(volume);
        ui.ShowMainPage();
        ui.ShowMusicVolume(volume);
    }

    public void Play()
    {
        sound.SaveSettings();
        scenes.LoadGame();
    }

    public void OpenSettings() => ui.ShowSettingsPage();

    public void Back()
    {
        sound.SaveSettings();
        ui.ShowMainPage();
    }

    public void SetMusicVolume(float value)
    {
        int percent = Mathf.RoundToInt(value);
        sound.SetMusicVolume(percent);
        ui.ShowMusicVolume(sound.GetMusicVolume());
    }

    public void Resume() => pauseMenu.Resume();

    public void ReturnToMainMenu()
    {
        sound.SaveSettings();
        scenes.LoadMainMenu();
    }

    public void Quit()
    {
        sound.SaveSettings();
        scenes.Quit();
    }
}
