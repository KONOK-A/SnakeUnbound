using XFFSM;
using XFGameFramework;

public class GamePlaying : FSMState
{
    private ArenaController _arena;

    public override void OnEnter() => _arena = ((Module)userData).LoadController<ArenaController>();

    public override void OnUpdate() => _arena.Tick();

    public override void OnExit() => _arena = null;
}
