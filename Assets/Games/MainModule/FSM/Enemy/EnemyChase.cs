public class EnemyChase : EnemyCombatState
{
    public override void OnFixedUpdate() => Enemy.MoveForCombat(attacking: false);
}
