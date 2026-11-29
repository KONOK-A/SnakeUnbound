using XFFSM;
using XFGameFramework;

public class Gaming : FSMState
{
    private ArenaController _arena;

    public override void OnEnter()
    {
        _arena = ((Module)userData).LoadController<ArenaController>();
        _arena.BeginRun();
    }

    public override void OnExit()
    {
        _arena.EndRun();
        _arena = null;
    }
}
