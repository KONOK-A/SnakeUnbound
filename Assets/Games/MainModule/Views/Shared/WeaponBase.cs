using System;
using UnityEngine;
using XFGameFramework;
using XFGameFramework.Overlap;
/// <summary>
/// 武器基类
/// </summary>
public abstract class WeaponBase : EquipBase
{
    public float firingRate;
    public float damage;
    public int parallelTargetCount;
    public float bulletSpeed;
    public string bulletName;
    public Transform currentEnemy;
    [Tooltip("子弹射出后存在的时间")]
    public float bulletExistTime;
    public bool canAttack;
    public Transform[] gunPos;
    protected float CurrentSeconds;
    protected OverlapBase2D OverlapCheck;
    private EnemyBase _enemyOwner;
    private AudioController.SoundGroup _shotGroup;
    private int _soundEmitterId;


    private void Awake()
    {
        OverlapCheck = GetComponent<OverlapBase2D>();
    }

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        currentEnemy = null;
        CurrentSeconds = 0f;
        var enemy = GetComponentInParent<EnemyBase>(true);
        _enemyOwner = enemy && enemy.weapon == this ? enemy : null;
        _shotGroup = _enemyOwner ? AudioController.SoundGroup.EnemyWeapon : AudioController.SoundGroup.PlayerWeapon;
        _soundEmitterId = GetInstanceID();
    }

    protected void PlayShotSound(string assetName)
    {
        Module.LoadController<AudioController>().PlaySound(assetName, AudioController.SoundPriority.Normal, _shotGroup, _soundEmitterId);
    }

    protected bool TryGetShotDirection(out Vector2 direction)
    {
        direction = Vector2.zero;
        if (Time.deltaTime <= 0f || firingRate <= 0f) return false;

        CurrentSeconds += Time.deltaTime;
        if (!canAttack)
        {
            transform.localRotation = Quaternion.identity;
            return false;
        }

        if (_enemyOwner)
        {
            var target = _enemyOwner.AttackTarget;
            currentEnemy = target.IsCombatHitbox() ? target.transform : null;
            if (currentEnemy) return TryFireAt(target.bounds.center, out direction);
            transform.localRotation = Quaternion.identity;
            return false;
        }

        var hits = OverlapCheck.Results;
        foreach (var hit in hits)
        {
            var collider = hit.collider;
            if (!collider.IsCombatHitbox() || collider.transform != currentEnemy) continue;

            return TryFireAt(currentEnemy.position, out direction);
        }

        currentEnemy = null;
        var eligibleCount = 0;
        foreach (var hit in hits)
        {
            var collider = hit.collider;
            if (collider.IsCombatHitbox() && UnityEngine.Random.Range(0, ++eligibleCount) == 0)
            {
                currentEnemy = collider.transform;
            }
        }

        if (!currentEnemy) transform.localRotation = Quaternion.identity;
        return false;
    }

    private bool TryFireAt(Vector2 point, out Vector2 direction)
    {
        var offset = point - (Vector2)transform.position;
        direction = offset.normalized;
        if (direction == Vector2.zero) return false;
        transform.up = direction;
        if (CurrentSeconds < 1f / firingRate) return false;

        if (_enemyOwner)
        {
            var range = _enemyOwner.AttackRange;
            if (offset.sqrMagnitude > range * range) return false;
            foreach (var muzzle in gunPos)
            {
                if (!_enemyOwner.HasLineOfSight(muzzle.position, point)) return false;
            }
        }

        CurrentSeconds = 0f;
        return true;
    }

    public virtual WeaponBase Init()
    {
        CurrentSeconds = 1.0f / firingRate;
        return this;
    }

    public virtual WeaponBase SetCanAttack(bool b)
    {
        canAttack = b;
        return this;
    }
}
