using UnityEngine;

[RequireComponent(typeof(UnitBody))]
public sealed class CitizenRoleAssignment : MonoBehaviour
{
    [SerializeField] private Archer archerPrefab;
    [SerializeField] private Swordsman swordsmanPrefab;
    [SerializeField] private Mage magePrefab;

    private UnitBody body;
    private UnitTraining training;

    private void Awake()
    {
        body = GetComponent<UnitBody>();
        training = GetComponentInParent<UnitTraining>();
    }

    public void AssignArcher()
    {
        Assign(archerPrefab);
    }

    public void AssignSwordsman()
    {
        Assign(swordsmanPrefab);
    }

    public void AssignMage()
    {
        Assign(magePrefab);
    }

    private void Assign(Unit prefab)
    {
        if (!training || !training.TryTrainRole(prefab, body))
        {
            body.TryReplaceWith(prefab);
        }
    }
}
