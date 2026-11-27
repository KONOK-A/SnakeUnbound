using System;
using UnityEngine;
using XFFSM;

public class EnemyShieldAttack : FSMState
{
    private const float ChargeSeconds = 1f;
    private const float BlastRadius = 3.8f;
    private const float Damage = 35f;
    private Enemy_Shield _enemy;
    private float _timer;
    private readonly ExplosionDamage<SnakeBase> _blast = new(static (segment, damage) => segment.OnDamage(damage));

    public override void OnEnter()
    {
        base.OnEnter();
        controller.SetBool("AttackEnd",false);
        _enemy = transform.GetComponent<Enemy_Shield>();
        if (_enemy == null)
            throw new Exception("获取Enemy组件失败!");
        _timer = 0;
        Brake();
        _enemy.ShowBlastWarning(BlastRadius, 0f);
    }

    public override void OnUpdate()
    {
        base.OnUpdate();
        if (!_enemy || !_enemy.isActiveAndEnabled) return;

        _timer += Time.deltaTime;
        if (_timer < ChargeSeconds)
        {
            _enemy.ShowBlastWarning(BlastRadius, _timer / ChargeSeconds);
            return;
        }

        var enemy = _enemy;
        _enemy = null;
        enemy.HideBlastWarning();
        var center = enemy.transform.position;
        enemy.Module.LoadController<EffectController>().ShowEffect(enemy.effectName, center);
        _blast.Apply(center, BlastRadius, enemy.ContactFilter2D, Damage);
        enemy.OnDead();
    }

    public override void OnFixedUpdate()
    {
        base.OnFixedUpdate();
        if (_enemy) Brake();
    }

    public override void OnExit()
    {
        base.OnExit();
        if (_enemy) _enemy.HideBlastWarning();
        _enemy = null;
    }

    private void Brake()
    {
        _enemy.rigidBody.linearVelocity = Vector2.zero;
        _enemy.rigidBody.angularVelocity = 0f;
    }
}
