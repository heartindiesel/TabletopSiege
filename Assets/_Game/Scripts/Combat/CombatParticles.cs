using CartoonFX;
using UnityEngine;

public sealed class CombatParticles : MonoBehaviour
{
    private ParticleSystem particles;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void DisableCameraShake()
    {
        CFXR_Effect.GlobalDisableCameraShake = true;
    }

    public static void Spawn(ParticleSystem prefab, Vector3 position, Quaternion rotation, BoardPlacement board,
        float scale = 1f)
    {
        if (!prefab || !board || !board.CombatParticlesPrefab) return;

        CombatParticles player = Instantiate(board.CombatParticlesPrefab, position, rotation, board.transform);
        player.Play(prefab, scale);
    }

    private void Play(ParticleSystem prefab, float scale)
    {
        ParticleSystem effect = Instantiate(prefab, transform.position, transform.rotation, transform);
        effect.transform.localScale = prefab.transform.localScale * scale;
        foreach (ParticleSystem system in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = system.main;
            main.loop = false;
            main.useUnscaledTime = true;
            main.stopAction = ParticleSystemStopAction.None;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
        effect.gameObject.SetActive(true);
        particles = effect;
        effect.Play(true);
    }

    public static Vector3 HitPoint(IDamageable target, Vector3 source)
    {
        Transform root = target is Unit unit ? unit.WorldRoot : target.transform;
        return root.TryGetComponent(out Collider collider)
            ? collider.ClosestPoint(source)
            : root.position + root.up * 0.02f;
    }

    private void LateUpdate()
    {
        if (!particles || !particles.IsAlive(true))
        {
            Destroy(gameObject);
        }
    }
}
