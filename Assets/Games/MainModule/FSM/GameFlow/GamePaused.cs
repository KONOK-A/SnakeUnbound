using UnityEngine;
using XFFSM;
using XFGameFramework;

public class GamePaused : FSMState
{
    private PausePanel _panel;
    private float _resumeTimeScale;

    public override void OnEnter()
    {
        _resumeTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        _panel = ((Module)userData).LoadPanel<PausePanel>();
    }

    public override void OnExit()
    {
        if (_panel) _panel.Close();
        _panel = null;
        Time.timeScale = _resumeTimeScale;
    }
}
