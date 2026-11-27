using System;
using XFFSM;

public class EnemyChase : FSMState
{
    private EnemyBase _enemy;
    public override void OnEnter()
    {
        base.OnEnter();
        _enemy = transform.GetComponent<EnemyBase>();
        if (_enemy == null)
            throw new Exception("获取Enemy组件失败!");
        
    }

    public override void OnFixedUpdate()
    {
        base.OnFixedUpdate();
        _enemy.MoveForCombat(attacking: false);
    }
}
