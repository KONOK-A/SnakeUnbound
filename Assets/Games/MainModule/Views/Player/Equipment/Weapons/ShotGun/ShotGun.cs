using UnityEngine;
using XFABManager;
using XFGameFramework;

/// <summary>
/// 霰弹枪
/// </summary>
public class ShotGun : WeaponBase
{
    public int bulletCount = 7;
    private void Update()
    {
        if (TryGetShotDirection(out var direction))
        {
            Shoot(bulletCount, direction);
        }
    }
    private void Shoot(int count,Vector2 direction)
    {
        PlayShotSound("霰弹1");

        var angle = direction.ToAngle();
        var originPos = transform.position;
        var radius = (gunPos[0].position - originPos).magnitude;
        for (int i = count / 2; i >= -count / 2; i--)
        {
            if (count % 2 == 0)
            {
                if(i == 0) continue;
            }
            var angle1 = angle + 5 * i;
            var dir1 = angle1.AngleToDirection2D().normalized;
            var pos1 = (Vector2)originPos + radius * direction;
            Shoot(dir1,pos1);
        }
    }
    private void Shoot(Vector2 direction,Vector2 position)
    {
        var bullet = Module.LoadView<Bullet>(bulletName);
        bullet.gameObject.SetActive(true);
        bullet.transform.position = position;
        bullet.transform.up = direction.normalized;
        bullet.InitWithData(direction, bulletSpeed, damage,bulletExistTime);
    }
}
