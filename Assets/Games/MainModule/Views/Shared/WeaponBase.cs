using System;
using UnityEngine;
using XFGameFramework;
using XFGameFramework.Overlap;
/// <summary>
/// 武器基类
/// </summary>
public abstract class WeaponBase : EquipBase
{
    private const int ScanPhaseCount = 17;
    private const double ShotClockTolerance = 1e-7;
    private static readonly Collider2D[] ScanHits = new Collider2D[100];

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
    protected double CurrentSeconds;
    protected OverlapBase2D OverlapCheck;
    private bool _aimedOnPreviousUpdate;
    private bool _aimedOnCurrentUpdate;
    private EnemyBase _enemyOwner;
    private AudioController.SoundGroup _shotGroup;
    private int _soundEmitterId;
    private OverlapCircle2D _targetCircle;
    private Collider2D _targetCollider;
    private double _scanPhase;
    private double _nextScanAt;

    internal bool UsesScheduledTargetScan => _targetCircle != null;
    internal float ProjectileDamageScale { private get; set; } = 1f;

    private void Awake()
    {
        OverlapCheck = GetComponent<OverlapBase2D>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (_targetCircle) ScheduleTargetScan(Time.timeAsDouble);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        _aimedOnCurrentUpdate = false;
        // A pooled parent can reactivate this gun without calling OnLoaded again.
        if (!gameObject.activeInHierarchy) CurrentSeconds = 0d;
        if (!_targetCircle) return;
        _targetCollider = null;
        currentEnemy = null;
    }

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        currentEnemy = null;
        CurrentSeconds = 0d;
        _aimedOnCurrentUpdate = false;
        var enemy = GetComponentInParent<EnemyBase>(true);
        _enemyOwner = enemy && enemy.weapon == this ? enemy : null;
        _shotGroup = _enemyOwner ? AudioController.SoundGroup.EnemyWeapon : AudioController.SoundGroup.PlayerWeapon;
        _soundEmitterId = GetInstanceID();
        ConfigureTargetScan();
    }

    protected void PlayShotSound(string assetName)
    {
        Module.LoadController<AudioController>().PlaySound(assetName, AudioController.SoundPriority.Normal, _shotGroup, _soundEmitterId);
    }

    protected void SpawnProjectile(Vector3 position, Vector2 direction)
    {
        Module.LoadController<ProjectileController>().Spawn(bulletName, position, direction, bulletSpeed,
            damage * ProjectileDamageScale, bulletExistTime);
    }

    protected bool TryGetShotDirection(out Vector2 direction)
    {
        direction = Vector2.zero;
        var deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return false;

        _aimedOnPreviousUpdate = _aimedOnCurrentUpdate;
        _aimedOnCurrentUpdate = false;
        if (!(firingRate > 0f)) return false;

        CurrentSeconds += deltaTime;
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

        if (_targetCircle) return TryFireWithScheduledTarget(out direction);
        return TryFireWithOverlapResults(out direction);
    }

    private void ConfigureTargetScan()
    {
        var previous = _targetCircle;
        _targetCircle = null;
        _targetCollider = null;
        if (!_enemyOwner && OverlapCheck is OverlapCircle2D circle && circle.GetType() == typeof(OverlapCircle2D)
            && (circle.enabled || circle == previous) && circle.Running && circle.UpdateMode == OverlapUpdateMode.Normal
            && (circle.onColliderEnter?.GetPersistentEventCount() ?? 0) == 0
            && (circle.onColliderExit?.GetPersistentEventCount() ?? 0) == 0)
        {
            _targetCircle = circle;
            circle.enabled = false;
            circle.Results.Clear();
            _scanPhase = (unchecked((uint)_soundEmitterId) % ScanPhaseCount) / (double)ScanPhaseCount;
            ScheduleTargetScan(Time.timeAsDouble);
        }
        else if (previous && !_enemyOwner)
        {
            previous.enabled = true;
        }
    }

    private void ScheduleTargetScan(double now)
    {
        var interval = 1d / _targetCircle.DetectionNumber;
        _nextScanAt = (Math.Floor(now / interval - _scanPhase) + _scanPhase + 1d) * interval;
        if (_nextScanAt <= now) _nextScanAt += interval;
    }

    private bool TryFireWithScheduledTarget(out Vector2 direction)
    {
        direction = Vector2.zero;
        var previous = _targetCollider;
        var valid = previous.IsCombatHitbox();
        var now = Time.timeAsDouble;
        var scheduled = now >= _nextScanAt;
        if (_targetCircle.Running && (scheduled || (!valid && !ReferenceEquals(previous, null))))
        {
            if (scheduled) ScheduleTargetScan(now);
            _targetCollider = FindTarget(valid ? previous : null);
            currentEnemy = _targetCollider ? _targetCollider.transform : null;
        }
        else if (!valid)
        {
            _targetCollider = null;
            currentEnemy = null;
        }

        if (!currentEnemy)
        {
            transform.localRotation = Quaternion.identity;
            return false;
        }

        // A new target starts firing from the next update, just like the overlap-based path.
        return valid && _targetCollider == previous && TryFireAt(currentEnemy.position, out direction);
    }

    private Collider2D FindTarget(Collider2D previous)
    {
        var scale = _targetCircle.transform.lossyScale;
        var radius = _targetCircle.Radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(_targetCircle.LayerMask);
        var count = Physics2D.defaultPhysicsScene.OverlapCircle(_targetCircle.transform.position, radius, filter, ScanHits);
        try
        {
            if (previous && Array.IndexOf(ScanHits, previous, 0, count) >= 0) return previous;

            Collider2D target = null;
            var eligibleCount = 0;
            for (var i = 0; i < count; i++)
            {
                var candidate = ScanHits[i];
                if (candidate.IsCombatHitbox() && UnityEngine.Random.Range(0, ++eligibleCount) == 0)
                    target = candidate;
            }
            return target;
        }
        finally
        {
            Array.Clear(ScanHits, 0, count);
        }
    }

    private bool TryFireWithOverlapResults(out Vector2 direction)
    {
        direction = Vector2.zero;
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
        var interval = 1d / firingRate;
        if (CurrentSeconds + ShotClockTolerance < interval)
        {
            _aimedOnCurrentUpdate = true;
            return false;
        }

        if (_enemyOwner)
        {
            var range = _enemyOwner.AttackRange;
            if (offset.sqrMagnitude > range * range) return false;
            foreach (var muzzle in gunPos)
            {
                if (!_enemyOwner.HasLineOfSight(muzzle.position, point)) return false;
            }
        }

        _aimedOnCurrentUpdate = true;
        // Preserve sub-frame timing during continuous fire. After a break or a missed
        // volley, start a full cooldown so reacquiring a target never releases a backlog.
        CurrentSeconds = _aimedOnPreviousUpdate && CurrentSeconds + ShotClockTolerance < 2d * interval
            ? Math.Max(0d, CurrentSeconds - interval)
            : 0d;
        return true;
    }

    public virtual WeaponBase Init()
    {
        CurrentSeconds = firingRate > 0f ? 1d / firingRate : 0d;
        _aimedOnCurrentUpdate = false;
        return this;
    }

    public virtual WeaponBase SetCanAttack(bool b)
    {
        canAttack = b;
        if (!b) _aimedOnCurrentUpdate = false;
        return this;
    }
}
