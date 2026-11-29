using UnityEngine;

/// <summary>
/// 霰弹枪
/// </summary>
public class ShotGun : WeaponBase
{
    public int bulletCount = 7;
    [SerializeField, Min(0f)] private float angleBetweenPellets = 5f;
    private float _extraSpread;

    internal void SetExtraSpread(float extraSpread) => _extraSpread = extraSpread;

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
        var spacing = angleBetweenPellets + _extraSpread;
        for (int i = count / 2; i >= -count / 2; i--)
        {
            if (count % 2 == 0)
            {
                if(i == 0) continue;
            }
            var angle1 = angle + spacing * i;
            var dir1 = angle1.AngleToDirection2D().normalized;
            var pos1 = (Vector2)originPos + radius * direction;
            SpawnProjectile(pos1, dir1);
        }
    }
}
