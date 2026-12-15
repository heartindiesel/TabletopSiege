using UnityEngine;

public abstract class Structure : IDamageable
{

    protected override void OnDeath()
    {
        Destroy(gameObject);
    }
}
