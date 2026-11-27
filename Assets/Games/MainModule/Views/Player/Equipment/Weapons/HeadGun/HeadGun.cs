using UnityEngine;

/// <summary>
/// 机炮实例
/// </summary>
public class HeadGun : WeaponBase
{
    protected override void OnEnable()
    {
        base.OnEnable();
        currentEnemy = null;
    }

    private void Update()
    {
        if (TryGetShotDirection(out var direction))
        {
            Shoot(direction);
        }
    }

    private void Shoot(Vector2 direction)
    {
        PlayShotSound("机炮4");
        foreach (var pos in gunPos)
        {
            var bullet = Module.LoadView<Bullet>(bulletName);
            bullet.transform.position = pos.position;
            bullet.transform.up = direction.normalized;
            bullet.InitWithData(direction, bulletSpeed, damage,bulletExistTime);
        }

    }
}
