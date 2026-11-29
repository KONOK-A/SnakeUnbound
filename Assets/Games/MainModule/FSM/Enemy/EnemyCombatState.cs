using UnityEngine;
using XFFSM;

public abstract class EnemyCombatState : FSMState
{
    internal const string CanEngage = "CanEngage";

    protected EnemyBase Enemy { get; private set; }

    public override void OnEnter()
    {
        if (!Enemy) Enemy = controller.GetComponent<EnemyBase>();
        if (!Enemy) throw new MissingComponentException("An enemy combat state requires EnemyBase.");
    }

    public override void OnUpdate()
    {
        if (Enemy.TryEvaluateEngagement(out var canEngage)) controller.SetBool(CanEngage, canEngage);
    }
}
