using System;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

public sealed class ResourceBank : MonoBehaviour
{
    [SerializeField, Min(0), FormerlySerializedAs("startingCoins")] private int startingGold = 100;
    [SerializeField, Min(0)] private int startingStone = 0;
    [SerializeField, Min(0)] private int startingWood = 0;
    [SerializeField, Min(0)] private int startingMeat = 0;
    [SerializeField, Min(0)] private int waveReward = 30;
    [SerializeField, Min(0)] private int rewardIncrease = 5;
    [SerializeField, Min(0), Tooltip("Zero leaves the base wave reward uncapped. Bonuses are added on top.")]
    private int maximumWaveReward;
    [SerializeField, Min(0)] private int cleanDefenseBonus = 8;
    [SerializeField, Min(0)] private int fastClearBonus = 6;
    [SerializeField, Min(0f), Tooltip("Maximum fight time for the speed bonus, measured after the last enemy spawns. Zero disables the bonus.")]
    private float fastClearSeconds = 20f;
    [SerializeField] private WaveManager waves;
    [SerializeField] private TMP_Text counter;
    [Header("Reward VFX")]
    [SerializeField] private ParticleSystem waveRewardParticles;
    [SerializeField] private Vector3 waveRewardOffset = new Vector3(0f, 0.37f, 0.34f);
    [SerializeField] private ParticleSystem[] productionParticles = Array.Empty<ParticleSystem>();
    [SerializeField] private ResourcePopup resourcePopup;

    public static readonly ResourceType[] Types =
    {
        ResourceType.Gold, ResourceType.Stone, ResourceType.Wood, ResourceType.Meat
    };

    private readonly int[] balances = new int[Types.Length];
    private BoardPlacement board;

    public event Action ResourcesChanged;

    private void Awake()
    {
        board = GetComponent<BoardPlacement>();
        balances[(int)ResourceType.Gold] = Mathf.Max(0, startingGold);
        balances[(int)ResourceType.Stone] = Mathf.Max(0, startingStone);
        balances[(int)ResourceType.Wood] = Mathf.Max(0, startingWood);
        balances[(int)ResourceType.Meat] = Mathf.Max(0, startingMeat);
        Refresh();
    }

    private void OnEnable()
    {
        if (waves) waves.WaveFinished += RewardWave;
    }

    private void OnDisable()
    {
        if (waves) waves.WaveFinished -= RewardWave;
    }

    public int GetAmount(ResourceType type) => balances[(int)type];

    public bool CanAfford(ResourceCost cost)
    {
        foreach (ResourceType type in Types)
        {
            if (GetAmount(type) < cost.GetAmount(type))
            {
                return false;
            }
        }
        return true;
    }

    public bool TrySpend(ResourceCost cost)
    {
        if (!CanAfford(cost))
        {
            return false;
        }

        foreach (ResourceType type in Types)
        {
            balances[(int)type] -= cost.GetAmount(type);
        }
        Refresh();
        return true;
    }

    public bool Add(ResourceType type, int amount, Transform source = null)
    {
        if (amount <= 0)
        {
            return false;
        }

        int previous = GetAmount(type);
        int next = (int)Math.Min(int.MaxValue, (long)previous + amount);
        if (next == previous) return false;

        balances[(int)type] = next;
        Refresh();
        if (source && board) PlayProductionReward(type, next - previous, source);
        return true;
    }

    private void PlayProductionReward(ResourceType type, int amount, Transform source)
    {
        int index = (int)type;
        Transform field = board.transform;
        if (index < productionParticles.Length)
            CombatParticles.Spawn(productionParticles[index], source.position + field.up * 0.032f, field.rotation, board);

        if (!resourcePopup) return;

        float height = source.TryGetComponent(out NavMeshAgent agent) ? Mathf.Max(0.045f, agent.height) : 0.045f;
        Vector3 position = source.position + field.up * (height + 0.012f);
        Instantiate(resourcePopup, position, field.rotation, field).Show(type, amount);
    }

    public void Refund(ResourceCost cost)
    {
        foreach (ResourceType type in Types)
        {
            balances[(int)type] = (int)Math.Min(int.MaxValue, (long)GetAmount(type) + cost.GetAmount(type));
        }
        Refresh();
    }

    private void RewardWave(int wave, bool cleanDefense, float? clearSeconds)
    {
        long reward = (long)Mathf.Max(0, waveReward) + (long)Mathf.Max(0, rewardIncrease) * Math.Max(0L, (long)wave - 1);
        int limit = maximumWaveReward > 0 ? maximumWaveReward : int.MaxValue;
        reward = Math.Min(limit, reward);
        if (cleanDefense) reward += Mathf.Max(0, cleanDefenseBonus);
        if (fastClearSeconds > 0f && clearSeconds is float duration && duration <= fastClearSeconds)
            reward += Mathf.Max(0, fastClearBonus);

        if (Add(ResourceType.Gold, (int)Math.Min(int.MaxValue, reward)) && board)
        {
            CombatParticles.Spawn(waveRewardParticles, board.transform.TransformPoint(waveRewardOffset),
                board.transform.rotation, board);
        }
    }

    private void Refresh()
    {
        if (counter) counter.text = $"Gold: {GetAmount(ResourceType.Gold)}";
        ResourcesChanged?.Invoke();
    }
}
