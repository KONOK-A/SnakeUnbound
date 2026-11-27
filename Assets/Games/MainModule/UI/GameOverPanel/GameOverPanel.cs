using UnityEngine;
using UnityEngine.UI;
using XFABManager;
using XFGameFramework;

public class GameOverPanel : Panel
{
    [SerializeField] private Text timeText;
    [SerializeField] private Text reasonText;
    private GameController GameController => Module.LoadController<GameController>();
    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        var game = GameController;
        timeText.text = $"存活时间  {SystemExtension.FormatDuration(game.RunElapsedSeconds)}";
        var reason = game.EndReason switch
        {
            GameEndReason.ObstacleCollision => "撞上障碍",
            GameEndReason.ArenaBoundary => "驶出作战区域",
            GameEndReason.HeadHealthDepleted => "车头生命耗尽",
            _ => string.Empty
        };
        reasonText.text = reason;
        reasonText.gameObject.SetActive(reason.Length > 0);

        var clip = AssetBundleManager.LoadAsset<AudioClip>(Module.ModuleName, "挑战失败");
        if (clip)
        {
            AudioPlayer.Play(AudioController.SoundName, clip, true);
        }
        System.GC.Collect();
    }

    public void OnBtnRestartClick()
    {
        GameController.Restart();
    }
    

    public void OnBtnMainMenuClick()
    {
        GameController.SetGameState(GameState.Start);
    }
}
