using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class PauseMenu : MonoBehaviour
{
    [SerializeField] private UIManager ui;
    [SerializeField] private SceneLoadManager scenes;
    [SerializeField] private BoardPlacement board;
    [SerializeField] private HandMenu handMenu;
    [SerializeField] private BuildingPlacement buildingPlacement;
    [SerializeField] private WaveManager waves;

    private readonly List<XRGrabInteractable> pausedGrabs = new List<XRGrabInteractable>();
    private InputAction pauseButton;
    private bool paused;
    private bool restoreHandMenu;
    private bool defeated;
    private float previousTimeScale;
    private double matchStartedAt;

    private void Awake()
    {
        pauseButton = new InputAction("Pause", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");
#if UNITY_EDITOR
        pauseButton.AddBinding("<Keyboard>/escape");
#endif
        ui.ShowPause(false);
    }

    private void Start() => matchStartedAt = Time.timeAsDouble;

    private void OnEnable()
    {
        pauseButton.Enable();
        if (waves) waves.PhaseChanged += HandleWavePhase;
    }

    private void Update()
    {
        if (defeated || scenes.IsLoading || !pauseButton.WasPressedThisFrame()) return;

        if (paused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (paused || defeated) return;

        FreezeGameplay();
        ui.ShowPause(true);
    }

    private void FreezeGameplay()
    {
        if (paused) return;

        paused = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        board.SetPaused(true);

        if (buildingPlacement) buildingPlacement.Cancel();
        restoreHandMenu = handMenu && handMenu.enabled;
        if (restoreHandMenu) handMenu.enabled = false;

        foreach (var grab in board.GetComponentsInChildren<XRGrabInteractable>())
        {
            if (!grab.enabled) continue;

            pausedGrabs.Add(grab);
            grab.enabled = false;
        }
    }

    public void Resume()
    {
        if (!defeated) RestoreGameplay();
    }

    private void HandleWavePhase(WaveManager.WavePhase phase)
    {
        if (phase != WaveManager.WavePhase.BaseDestroyed || defeated) return;

        defeated = true;
        int reachedWave = waves.WaveNumber;
        int bestWave = PlayerPrefs.GetInt(WaveManager.BestWaveKey);
        if (reachedWave > bestWave)
        {
            bestWave = reachedWave;
            PlayerPrefs.SetInt(WaveManager.BestWaveKey, bestWave);
            PlayerPrefs.Save();
        }

        FreezeGameplay();
        ui.ShowPause(false);
        ui.ShowDefeat(reachedWave, bestWave, (int)(Time.timeAsDouble - matchStartedAt));
    }

    private void RestoreGameplay()
    {
        if (!paused) return;

        paused = false;
        if (ui) ui.ShowPause(false);
        Time.timeScale = previousTimeScale;
        if (board) board.SetPaused(false);
        if (handMenu && restoreHandMenu) handMenu.enabled = true;
        foreach (var grab in pausedGrabs)
        {
            if (grab) grab.enabled = true;
        }
        pausedGrabs.Clear();
    }

    private void OnDisable()
    {
        pauseButton.Disable();
        if (waves) waves.PhaseChanged -= HandleWavePhase;
        RestoreGameplay();
    }

    private void OnDestroy() => pauseButton.Dispose();
}
