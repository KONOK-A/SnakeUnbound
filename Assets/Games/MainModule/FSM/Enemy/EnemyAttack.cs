using System;
using XFFSM;

public class EnemyAttack : FSMState
{
    private EnemyBase _enemy;
    
    public override void OnEnter()
    {
        base.OnEnter();
        _enemy = transform.GetComponent<EnemyBase>();
        if (_enemy == null)
            throw new Exception("获取Enemy组件失败!");
        _enemy.weapon.SetCanAttack(true);
    }

    public override void OnFixedUpdate()
    {
        base.OnFixedUpdate();
        _enemy.MoveForCombat(attacking: true);
    }

    public override void OnExit()
    {
        base.OnExit();
        _enemy.weapon.SetCanAttack(false);
    } 
}
