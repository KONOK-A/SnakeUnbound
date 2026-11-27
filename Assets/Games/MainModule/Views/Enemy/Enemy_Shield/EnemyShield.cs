using System;
using UnityEngine;
using XFGameFramework.Overlap;

public class EnemyShield : Shield
{
    private EnemyBase _owner;

    public override void OnResumeDamage(float damage)
    {
        if (!(damage > 0f) || !isActiveAndEnabled || !collider2d.enabled) return;

        if (!_owner) _owner = GetComponentInParent<EnemyBase>();
        if (_owner) _owner.ApplyHitBrake();
        base.OnResumeDamage(damage);
    }

    protected override void OnCollision(Collision2D other)
    {
    }


}
