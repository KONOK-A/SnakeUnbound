using XFGameFramework;

public class PausePanel : Panel
{
    public void OnBtnBackClick()
    {
        Module.LoadController<GameController>().Resume();
    }

    public void OnBtnMenuClick()
    {
        Module.LoadController<GameController>().SetGameState(GameState.Start);
    }

    public void OnBtnSettingClick()
    {
        Module.LoadPanel<SettingPanel>();
    }

    public void OnBtnMenuBookClick()
    {
        Module.LoadPanel<Description>();
    }
}
