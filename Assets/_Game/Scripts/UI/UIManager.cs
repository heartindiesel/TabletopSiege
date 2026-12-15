using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UIManager : MonoBehaviour
{
    [SerializeField] private GameObject mainPage;
    [SerializeField] private TMP_Text bestWaveLabel;
    [SerializeField] private GameObject settingsPage;
    [SerializeField] private GameObject howToPlayPage;
    [SerializeField] private GameObject[] tutorialSlides = System.Array.Empty<GameObject>();
    [SerializeField] private TMP_Text tutorialPageNumber;
    [SerializeField] private Button tutorialPrevious;
    [SerializeField] private GameObject tutorialNext;
    [SerializeField] private GameObject tutorialPlay;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject defeatPanel;
    [SerializeField] private TMP_Text defeatStats;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private TMP_Text musicPercent;

    private int tutorialSlide;

    public void ShowMainPage()
    {
        ShowPage(mainPage);
        if (bestWaveLabel) bestWaveLabel.text = $"Best wave  {PlayerPrefs.GetInt(WaveManager.BestWaveKey)}";
    }

    public void ShowSettingsPage() => ShowPage(settingsPage);

    public void ShowHowToPlayPage()
    {
        if (!howToPlayPage || tutorialSlides.Length == 0) return;

        ShowTutorialSlide(0);
        ShowPage(howToPlayPage);
    }

    public void TurnTutorialPage(int direction)
    {
        if (!howToPlayPage || !howToPlayPage.activeInHierarchy || tutorialSlides.Length == 0) return;

        ShowTutorialSlide(Mathf.Clamp(tutorialSlide + direction, 0, tutorialSlides.Length - 1));
    }

    private void ShowPage(GameObject page)
    {
        if (mainPage) mainPage.SetActive(mainPage == page);
        if (settingsPage) settingsPage.SetActive(settingsPage == page);
        if (howToPlayPage) howToPlayPage.SetActive(howToPlayPage == page);
    }

    private void ShowTutorialSlide(int index)
    {
        tutorialSlide = index;
        for (int i = 0; i < tutorialSlides.Length; i++)
        {
            tutorialSlides[i].SetActive(i == index);
        }

        bool lastSlide = index == tutorialSlides.Length - 1;
        tutorialPageNumber.text = $"{index + 1} / {tutorialSlides.Length}";
        tutorialPrevious.interactable = index > 0;
        tutorialNext.SetActive(!lastSlide);
        tutorialPlay.SetActive(lastSlide);
    }

    public void ShowPause(bool visible)
    {
        if (pausePanel) pausePanel.SetActive(visible);
    }

    public void ShowDefeat(int reachedWave, int bestWave, int secondsPlayed)
    {
        if (!defeatPanel || !defeatStats) return;

        defeatStats.text = $"Wave reached  {reachedWave}\nBest wave  {bestWave}\nTime  {secondsPlayed / 60:00}:{secondsPlayed % 60:00}";
        defeatPanel.SetActive(true);
    }

    public void ShowMusicVolume(int percent)
    {
        if (musicSlider) musicSlider.SetValueWithoutNotify(percent);
        if (musicPercent) musicPercent.text = percent + "%";
    }
}
