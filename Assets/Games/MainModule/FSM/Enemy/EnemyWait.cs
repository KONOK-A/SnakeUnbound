using UnityEngine;

public class EnemyWait : EnemyCombatState
{
    private const string Recovering = "Recovering";
    private float _timer;

    public override void OnEnter()
    {
        base.OnEnter();
        _timer = 0f;
        controller.SetBool(Recovering, true);
    }

    public override void OnUpdate()
    {
        base.OnUpdate();
        _timer += Time.deltaTime;
        if (_timer >= Enemy.waitTime) controller.SetBool(Recovering, false);
    }

    public override void OnFixedUpdate() => Enemy.MoveForCombat(Enemy.AttackTarget.IsCombatHitbox());
}
