using XFFSM;
using XFGameFramework;

public class GameLoading : FSMState
{
    public override void OnEnter() => ((Module)userData).LoadController<GameController>().LoadPendingScene();
}
