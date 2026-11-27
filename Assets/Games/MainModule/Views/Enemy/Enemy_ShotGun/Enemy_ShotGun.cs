using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_ShotGun : EnemyBase
{
    internal override float AttackEntryRatio => .7f;
    internal override float PreferredRangeRatio => .66f;

    protected override Vector2 GetAttackVelocity(Vector2 toward, float distance)
    {
        var targetBody = AttackTarget.attachedRigidbody;
        var targetVelocity = targetBody ? targetBody.linearVelocity : Vector2.zero;
        if (targetVelocity.sqrMagnitude < .01f) return Vector2.zero;

        // Match the car's motion while aiming, and correct only the difference in range.
        var rangeError = distance - AttackRange * PreferredRangeRatio;
        var correction = Mathf.Clamp(rangeError * 2.2f, -Speed * .3f, Speed * .55f);
        return Vector2.ClampMagnitude(targetVelocity + toward * correction, Speed);
    }

    public override void OnDead()
    {
        base.OnDead();
        if (IsDropItem)
        {
            var item = Module.LoadView<ShootGunItem>();
            item.transform.position = transform.position;
        }
        Close();
    }
}
