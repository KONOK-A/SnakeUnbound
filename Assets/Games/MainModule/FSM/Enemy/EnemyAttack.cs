public class EnemyAttack : EnemyCombatState
{
    public override void OnEnter()
    {
        base.OnEnter();
        Enemy.weapon.SetCanAttack(true);
    }

    public override void OnFixedUpdate() => Enemy.MoveForCombat(attacking: true);

    public override void OnExit() => Enemy.weapon.SetCanAttack(false);
}
