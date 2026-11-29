

using UnityEngine;

/// <summary>
/// 机炮实例
/// </summary>
public class MachineGun : WeaponBase
{
    private void Update()
    {
        if (TryGetShotDirection(out var direction))
        {
            Shoot(direction);
        }
    }

    private void Shoot(Vector2 direction)
    {
        PlayShotSound("机炮3");
        SpawnProjectile(gunPos[0].position, direction);
    }
}
