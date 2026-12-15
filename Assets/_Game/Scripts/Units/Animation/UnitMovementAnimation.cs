using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Animator))]
public sealed class UnitMovementAnimation : MonoBehaviour
{
    private static readonly int Moving = Animator.StringToHash("Moving");

    private Animator animator;
    private NavMeshAgent agent;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        agent = GetComponentInParent<NavMeshAgent>();
    }

    private void LateUpdate()
    {
        bool moving = agent && agent.isOnNavMesh && agent.velocity.sqrMagnitude > 0.000001f;
        animator.SetBool(Moving, moving);
    }
}
