

using UnityEngine;
using XFABManager;
using XFGameFramework;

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
        var bullet = Module.LoadView<Bullet>(bulletName);
        bullet.transform.position = gunPos[0].position;
        bullet.transform.up = direction.normalized;
        bullet.InitWithData(direction, bulletSpeed, damage,bulletExistTime);
    }
}
