using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(TMP_Text))]
public sealed class WaveStatusView : MonoBehaviour
{
    [SerializeField] private WaveManager manager;
    [SerializeField] private TMP_Text waveTitle;
    [SerializeField] private Button startWaveButton;

    private TMP_Text label;
    private WaveManager.WavePhase lastPhase;
    private int lastWave;
    private int lastValue = -1;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
    }

    private void LateUpdate()
    {
        if (!manager)
        {
            return;
        }

        WaveManager.WavePhase phase = manager.Phase;
        bool waitingForStart = phase == WaveManager.WavePhase.WaitingForStart;
        if (startWaveButton)
        {
            if (startWaveButton.gameObject.activeSelf != waitingForStart)
                startWaveButton.gameObject.SetActive(waitingForStart);
            startWaveButton.interactable = manager.CanStartFirstWave;
        }

        int wave = manager.WaveNumber;
        int value = phase == WaveManager.WavePhase.Preparing ? Mathf.CeilToInt(manager.SecondsRemaining) :
            manager.EnemiesRemaining;
        if (lastPhase == phase && lastWave == wave && lastValue == value)
        {
            return;
        }

        lastPhase = phase;
        lastWave = wave;
        lastValue = value;
        bool hasSeparateTitle = waveTitle;
        if (hasSeparateTitle) waveTitle.text = $"WAVE {wave}";
        switch (phase)
        {
            case WaveManager.WavePhase.WaitingForStart:
                label.text = "Ready";
                break;
            case WaveManager.WavePhase.Preparing:
                label.text = hasSeparateTitle ? $"{value / 60:00}:{value % 60:00}" : $"Wave {wave} in {value} s";
                break;
            case WaveManager.WavePhase.Spawning:
                label.text = hasSeparateTitle ? "Enemies arriving" : $"Wave {wave} · Enemies arriving";
                break;
            case WaveManager.WavePhase.Fighting:
                label.text = hasSeparateTitle ? $"{value} left" : $"Wave {wave} · {value} left";
                break;
            case WaveManager.WavePhase.Completed:
                label.text = hasSeparateTitle ? "Waves cleared" : "All waves cleared";
                break;
            default:
                label.text = "Base destroyed";
                break;
        }
    }
}
