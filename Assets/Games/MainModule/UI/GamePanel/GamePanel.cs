using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using XFGameFramework;

public class GamePanel : Panel
{
   private const string ControlsHintSeenKey = "MainModule.ControlsHintSeen";
   private const int ControlsHintDuration = 12;

   public Text timeText;
   public Text segCountText;
   public Text headHpText;
   public Text headSpeedText;
   public Text enemyCountText;
   [SerializeField] private Text foodPickupText;
   [SerializeField] private Text waveStatusText;
   [SerializeField] private GameObject controlsHint;
   [SerializeField] private GameObject boundaryWarning;
   [SerializeField] private OpeningCarrierMarker openingCarrierMarker;
   private int _seconds;
   private int _wave;
   private int _secondsUntilWave;
   private GameController _gameController;
   private SnakeHead _snakeHead;

   public override void OnLoaded(params object[] param)
   {
      base.OnLoaded(param);
      _gameController = Module.LoadController<GameController>();
      _seconds = 0;
      _wave = 0;
      _secondsUntilWave = -1;
      _snakeHead = null;
      timeText.text = "00:00";
      segCountText.text = headHpText.text = headSpeedText.text = "—";
      enemyCountText.text = "0";
      foodPickupText.text = $"食物 · 车头生命 +{Food.HealAmount}";
      controlsHint.SetActive(PlayerPrefs.GetInt(ControlsHintSeenKey, 0) == 0);
      boundaryWarning.SetActive(false);
      ClearOpeningCarrier();
   }

   public GamePanel SetPlayer(SnakeHead snakeHead)
   {
      _snakeHead = snakeHead;
      return this;
   }

   internal void ShowOpeningCarrier(EnemyBase enemy, int enemyType) =>
      openingCarrierMarker.Show(enemy, enemyType);

   internal void ClearOpeningCarrier() => openingCarrierMarker.Clear();

   internal void SetWaveStatus(int wave, int secondsUntilWave)
   {
      if (_wave == wave && _secondsUntilWave == secondsUntilWave) return;

      _wave = wave;
      _secondsUntilWave = secondsUntilWave;
      waveStatusText.text = $"第 {wave} 波  ·  下波 {SystemExtension.FormatDuration(secondsUntilWave)}";
   }

   public void Update()
   {
      if (_snakeHead != null)
      {
         var elapsed = _gameController.RunElapsedSeconds;
         if (elapsed != _seconds)
         {
            _seconds = elapsed;
            timeText.text = SystemExtension.FormatDuration(_seconds);
         }
         if (controlsHint.activeSelf && elapsed >= ControlsHintDuration)
         {
            controlsHint.SetActive(false);
            PlayerPrefs.SetInt(ControlsHintSeenKey, 1);
            PlayerPrefs.Save();
         }
         if (boundaryWarning.activeSelf != _snakeHead.IsApproachingBoundary)
         {
            boundaryWarning.SetActive(_snakeHead.IsApproachingBoundary);
         }

         segCountText.text = $"{_snakeHead.Segments.Count} 节";
         headHpText.text = Mathf.CeilToInt(_snakeHead.Hp).ToString(CultureInfo.InvariantCulture);
         headSpeedText.text = _snakeHead.Speed.ToString("F1", CultureInfo.InvariantCulture);
      }

      enemyCountText.text = _gameController.CurrentEnemyCount.ToString(CultureInfo.InvariantCulture);
   }

   public void OnBtnPauseClicked()
   {
      _gameController.Pause();
   }
}
