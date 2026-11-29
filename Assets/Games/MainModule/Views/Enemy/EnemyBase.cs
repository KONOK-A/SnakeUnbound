using System;
using System.Collections.Generic;
using UnityEngine;
using XFFSM;
using XFGameFramework;
using XFGameFramework.Overlap;

public enum EnemyDrop
{
    None,
    Equipment,
    Food
}

/// <summary>
/// 敌人基类
/// </summary>
public abstract class EnemyBase : View
{
    [SerializeField]private float hp;
    [SerializeField]private float speed;
    public float waitTime;
    public Rigidbody2D rigidBody;
    public WeaponBase weapon;
    public OverlapBase2D overlapCheck;
    public FSMController fsmController;
    public List<SpriteRenderer> sprites;
    public float Hp { get; protected set; }
    public float Speed { get; protected set; }
    public Transform Target
    {
        get => _target;
        set
        {
            _target = value;
            _targetSnake = value ? value.GetComponent<SnakeHead>() : null;
            _pursuitTarget = AttackTarget = null;
            _attackTargetOccluded = false;
            _nextDecisionAt = 0d;
        }
    }

    private const double DecisionInterval = .15d;
    private const double AttackSightGrace = .33d;
    private const double HitBrakeRecovery = .14d;
    private const double HitBrakeInterval = .20d;
    private const float HitBrakeFactor = .4f;
    private const float TurnSpeed = 400f;
    private const double HitFlashDuration = .11d;
    private const double HitFlashPeak = .016d;
    private const double HitFlashInterval = .18d;
    private static readonly Color HitFlashLight = new(1.85f, 1.68f, 1.52f, 1f);
    private readonly EnemySteering _steering = new();
    private readonly List<(SpriteRenderer Renderer, Color Tint)> _hitFlashSprites = new();
    private Transform _target;
    private SnakeHead _targetSnake;
    private Collider2D _pursuitTarget;
    private double _nextDecisionAt;
    private double _lastAttackSightAt;
    private double _lastHitBrakeAt = double.NegativeInfinity;
    private double _lastHitFlashAt = double.NegativeInfinity;
    private bool _attackTargetOccluded;
    private int _strafeSide;
    internal Collider2D AttackTarget { get; private set; }
    internal float AttackRange { get; private set; }
    internal virtual float AttackEntryRatio => .9f;
    internal virtual float PreferredRangeRatio => .72f;
    internal virtual float AttackStrafeFactor => .36f;

    private EnemyDrop _drop;
    protected bool IsDropItem => _drop == EnemyDrop.Equipment;

    private void OnBecameVisible()
    {
        if (weapon) weapon.enabled = true;
    }
    
    private void OnBecameInvisible()
    {
        if (weapon) weapon.enabled = false;
    }

    protected override void OnDisable()
    {
        ClearHitFlash();
        base.OnDisable();
    }
    /// <summary>
    /// View加载完成回调
    /// </summary>
    /// <param name="param">血量倍率、追击目标、掉落类型、位置和可选的作战区域</param>
    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        ClearHitFlash();
        _lastHitFlashAt = double.NegativeInfinity;
        //血量增益
        float p = (float)param[0];
        Hp = hp * p;
        //追击目标
        Transform target = (Transform)param[1];
        Target = target;
        if (param[2] is EnemyDrop drop)
        {
            _drop = drop;
        }
        else
        {
            SetItem((bool)param[2]);
        }
        //设置位置
        Vector2 pos = (Vector2)param[3];
        SetPosition(pos);
        rigidBody.rotation = 0f;
        rigidBody.linearVelocity = Vector2.zero;
        rigidBody.angularVelocity = 0f;
        Speed = speed;
        _lastHitBrakeAt = double.NegativeInfinity;
        // Keep the range authored in the prefab and let the AI own target selection.
        AttackRange = overlapCheck is OverlapCircle2D circle ? circle.Radius : 0f;
        overlapCheck.enabled = false;
        if (weapon)
        {
            weapon.ProjectileDamageScale = 1f;
            weapon.SetCanAttack(false).Init();
        }
        var phase = unchecked((uint)GetInstanceID());
        _strafeSide = (phase & 2) == 0 ? -1 : 1;
        _nextDecisionAt = Time.timeAsDouble + DecisionInterval * (phase % 11) / 11d;
        var arena = param.Length > 4 ? param[4] as Collider2D : null;
        var bodyRadius = ((Vector2)GetComponent<Collider2D>().bounds.extents).magnitude;
        _steering.Reset(arena, gameObject.layer, GetSteeringRadius(bodyRadius) + .08f, _strafeSide, phase);
    }
    protected virtual void Update()
    {
        if (Time.timeScale > 0f) UpdateHitFlash(Time.timeAsDouble);
    }

    internal bool TryEvaluateEngagement(out bool canEngage)
    {
        canEngage = false;
        var now = Time.timeAsDouble;
        if (now < _nextDecisionAt || Time.timeScale == 0f || !isActiveAndEnabled) return false;

        _nextDecisionAt = now + DecisionInterval;
        SelectCombatTargets(now);
        canEngage = AttackTarget && (!weapon || weapon.enabled);
        return true;
    }

    protected virtual float GetSteeringRadius(float bodyRadius) => bodyRadius;

    private void SelectCombatTargets(double now)
    {
        var origin = weapon ? (Vector2)weapon.transform.position : rigidBody.position;
        if (weapon && AttackTarget.IsCombatHitbox())
        {
            var point = (Vector2)AttackTarget.bounds.center;
            if ((point - origin).sqrMagnitude <= AttackRange * AttackRange)
            {
                var visible = HasLineOfSight(origin, point);
                if (visible) _lastAttackSightAt = now;
                if (visible || now - _lastAttackSightAt < AttackSightGrace)
                {
                    _pursuitTarget = AttackTarget;
                    _attackTargetOccluded = !visible;
                    return;
                }
            }
        }

        _attackTargetOccluded = false;
        var range = AttackRange * (AttackTarget.IsCombatHitbox() ? 1f : AttackEntryRatio);
        var closest = float.PositiveInfinity;
        var closestInSight = float.PositiveInfinity;
        Collider2D pursuit = null, attack = null;

        if (_targetSnake && _targetSnake.gameObject.activeInHierarchy)
        {
            foreach (var segment in _targetSnake.Segments)
            {
                Consider(segment.CombatCollider);
            }
        }
        else if (Target && Target.TryGetComponent<Collider2D>(out var hitbox))
        {
            Consider(hitbox);
        }

        _pursuitTarget = attack ? attack : pursuit;
        AttackTarget = attack;
        if (attack) _lastAttackSightAt = now;
        return;

        void Consider(Collider2D candidate)
        {
            if (!candidate.IsCombatHitbox()) return;
            var center = (Vector2)candidate.bounds.center;
            var distanceSquared = (center - origin).sqrMagnitude;
            var score = distanceSquared * (candidate == _pursuitTarget ? .8f : 1f);
            if (score < closest)
            {
                closest = score;
                pursuit = candidate;
            }
            var attackDistanceSquared = weapon ? distanceSquared : (candidate.ClosestPoint(origin) - origin).sqrMagnitude;
            if (attackDistanceSquared > range * range || score >= closestInSight || !HasLineOfSight(origin, center)) return;
            closestInSight = score;
            attack = candidate;
        }
    }

    internal bool HasLineOfSight(Vector2 from, Vector2 to) => _steering.HasLineOfSight(from, to);

    internal void MoveForCombat(bool attacking)
    {
        if (!Target || !Target.gameObject.activeInHierarchy)
        {
            rigidBody.linearVelocity = Vector2.zero;
            return;
        }

        var position = rigidBody.position;
        var targetPosition = _pursuitTarget.IsCombatHitbox() ? (Vector2)_pursuitTarget.bounds.center : (Vector2)Target.position;
        var offset = targetPosition - position;
        var distance = offset.magnitude;
        var toward = offset.normalized;
        var desired = toward * Speed;
        var engaging = attacking && AttackTarget.IsCombatHitbox();
        if (engaging)
            desired = _attackTargetOccluded ? Vector2.zero : GetAttackVelocity(toward, distance);

        var step = Time.fixedDeltaTime;
        var recovered = Mathf.Clamp01((float)((Time.timeAsDouble - _lastHitBrakeAt) / HitBrakeRecovery));
        var speedFactor = Mathf.Lerp(HitBrakeFactor, 1f, recovered);
        var currentVelocity = rigidBody.linearVelocity;
        var maxVelocityChange = Speed * 7f * step;
        var accelerated = Vector2.MoveTowards(currentVelocity, desired * speedFactor, maxVelocityChange);
        var velocity = _steering.Steer(position, accelerated, desired, step);
        if (_steering.IsAvoidingObstacle)
            velocity = Vector2.MoveTowards(currentVelocity, velocity * speedFactor, maxVelocityChange);
        rigidBody.linearVelocity = velocity;
        var facing = engaging || velocity.sqrMagnitude < .001f ? toward : velocity;
        if (facing.sqrMagnitude > .001f)
        {
            var angle = Vector2.SignedAngle(Vector2.up, facing);
            rigidBody.MoveRotation(Mathf.MoveTowardsAngle(rigidBody.rotation, angle, TurnSpeed * step));
        }
    }

    protected virtual Vector2 GetAttackVelocity(Vector2 toward, float distance)
    {
        var separation = distance - AttackRange * PreferredRangeRatio;
        var radialSpeed = Mathf.Clamp(separation * 1.7f, -Speed * .65f, Speed * .7f);
        var lateral = Vector2.Perpendicular(toward) * (_strafeSide * AttackStrafeFactor * Speed);
        return toward * radialSpeed + lateral;
    }

    internal void ApplyHitBrake()
    {
        var now = Time.timeAsDouble;
        if (Hp <= 0f || now - _lastHitBrakeAt < HitBrakeInterval) return;

        _lastHitBrakeAt = now;
        rigidBody.linearVelocity *= HitBrakeFactor;
    }

    public virtual void OnDamage(float damage)
    {
        if (Hp <= 0f || !(damage > 0f)) return;
        Hp -= damage;
        if (Hp <= 0)
        {
            Hp = 0;
            //该部分死亡了
            OnDead();
            return;
        }

        ApplyHitBrake();
        StartHitFlash(Time.timeAsDouble);
    }

    private void StartHitFlash(double now)
    {
        if (sprites == null || now - _lastHitFlashAt < HitFlashInterval) return;

        ClearHitFlash();
        _lastHitFlashAt = now;
        foreach (var sprite in sprites)
            if (sprite) _hitFlashSprites.Add((sprite, sprite.color));
        SetHitFlash(1f);
    }

    private void UpdateHitFlash(double now)
    {
        if (_hitFlashSprites.Count == 0) return;

        var elapsed = now - _lastHitFlashAt;
        if (elapsed >= HitFlashDuration)
        {
            ClearHitFlash();
            return;
        }

        var remaining = 1f - Mathf.Clamp01((float)((elapsed - HitFlashPeak) / (HitFlashDuration - HitFlashPeak)));
        SetHitFlash(remaining * remaining);
    }

    private void SetHitFlash(float strength)
    {
        var light = Color.Lerp(Color.white, HitFlashLight, strength);
        foreach (var (sprite, tint) in _hitFlashSprites)
            if (sprite) sprite.color = tint * light;
    }

    private void ClearHitFlash()
    {
        foreach (var (sprite, tint) in _hitFlashSprites)
            if (sprite) sprite.color = tint;
        _hitFlashSprites.Clear();
    }
    
    public virtual EnemyBase SetTarget(Transform target)
    {
        Target = target;
        return this;
    }

    public virtual EnemyBase SetItem(bool b)
    {
        _drop = b ? EnemyDrop.Equipment : EnemyDrop.None;
        return this;
    }

    public virtual EnemyBase SetPosition(Vector2 pos)
    {
        transform.position = pos;
        rigidBody.position = pos;
        return this;
    }
    public virtual void OnDead()
    {
        ClearHitFlash();
        Module.LoadController<AudioController>().PlaySound("机体爆炸1");
        Module.LoadController<EffectController>().ShowEffect("AABomb", transform.position);
        Module.LoadController<GameController>().ReduceEnemyCount();

        if (_drop == EnemyDrop.Food)
        {
            var food = Module.LoadView<Food>();
            if (food) food.transform.position = transform.position;
        }
    }
}
