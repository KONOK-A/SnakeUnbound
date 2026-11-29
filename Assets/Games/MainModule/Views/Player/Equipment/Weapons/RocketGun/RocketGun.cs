using UnityEngine;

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
        int index = Random.Range(0, gunPos.Length);
        SpawnProjectile(gunPos[index].position, direction);
    }
}
