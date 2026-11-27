using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using XFGameFramework;

public class GamePanel : Panel
{
   public Text timeText;
   public Text segCountText;
   public Text headHpText;
   public Text headSpeedText;
   public Text enemyCountText;
   [SerializeField] private Text foodPickupText;
   private int _seconds;
   private float _timer;
   private SnakeHead _snakeHead;

   public override void OnLoaded(params object[] param)
   {
      base.OnLoaded(param);
      _seconds = 0;
      _timer = 0;
      _snakeHead = null;
      timeText.text = "00:00";
      segCountText.text = headHpText.text = headSpeedText.text = "—";
      enemyCountText.text = "0";
      foodPickupText.text = $"食物 · 车头生命 +{Food.HealAmount}";
   }

   public GamePanel SetPlayer(SnakeHead snakeHead)
   {
      _snakeHead = snakeHead;
      return this;
   }
   

   public void Update()
   {
      _timer += Time.deltaTime;
      if (_timer >= 1f)
      {
         var elapsed = Mathf.FloorToInt(_timer);
         _timer -= elapsed;
         _seconds += elapsed;
         timeText.text = $"{_seconds / 60:00}:{_seconds % 60:00}";
      }

      if (_snakeHead != null)
      {
         segCountText.text = $"{_snakeHead.Segments.Count} 节";
         headHpText.text = _snakeHead.Hp.ToString(CultureInfo.InvariantCulture);
         headSpeedText.text = _snakeHead.Speed.ToString("F1", CultureInfo.InvariantCulture);
      }

      enemyCountText.text = Module.LoadController<GameController>().CurrentEnemyCount.ToString(CultureInfo.InvariantCulture);
   }

   public void OnBtnPauseClicked()
   {
      Module.LoadPanel<PausePanel>();
   }
}
