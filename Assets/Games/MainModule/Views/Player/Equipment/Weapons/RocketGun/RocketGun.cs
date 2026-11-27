using UnityEngine;
using XFABManager;
using XFGameFramework;

/// <summary>
/// 火箭炮
/// </summary>
public class RocketGun : WeaponBase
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
        PlayShotSound("火箭发射");
        var bullet = Module.LoadView<Bullet>(bulletName);
        int index = Random.Range(0, gunPos.Length);
        bullet.transform.position = gunPos[index].position;
        bullet.transform.up = direction.normalized;
        bullet.InitWithData(direction, bulletSpeed, damage,bulletExistTime);
    }
}
