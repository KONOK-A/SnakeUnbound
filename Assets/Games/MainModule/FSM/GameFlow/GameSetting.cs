using System;
using XFFSM;
using XFGameFramework;

public class GameSetting : FSMState
{
    private Module _module;
    private GameSettingPanel _settingPanel;
    public override void OnEnter()
    {
        base.OnEnter();
        _module = userData as Module;
        if (_module == null)
        {
            throw new Exception("参数传递异常!");
        }
        _settingPanel = _module.LoadPanel<GameSettingPanel>();
        _module.LoadController<GameController>().PrepareArena();
    }

    public override void OnExit()
    {
        base.OnExit();
        if (_settingPanel != null)
        {
            _settingPanel.Close();
            _settingPanel = null;
        }
    } 
}
