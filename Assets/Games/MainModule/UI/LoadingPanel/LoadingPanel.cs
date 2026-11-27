using UnityEngine;
using UnityEngine.UI;
using XFGameFramework;

public class LoadingPanel : Panel
{
   [SerializeField] private Text progressText;
   [SerializeField] private Image progressFill;

   private float _targetProgress;
   private float _currentProgress;
   private int _displayedPercent = -1;

   public bool IsDone => _currentProgress >= 1f;

   public override void OnLoaded(params object[] param)
   {
      base.OnLoaded(param);
      _targetProgress = _currentProgress = 0f;
      _displayedPercent = -1;
      UpdateDisplay();
   }

   public void UpdateProgress(float progress)
   {
      _targetProgress = Mathf.Max(_targetProgress, Mathf.Clamp01(progress));
   }

   private void Update()
   {
      if (_currentProgress >= _targetProgress) return;
      _currentProgress = Mathf.MoveTowards(_currentProgress, _targetProgress, Time.unscaledDeltaTime * 1.1f);
      UpdateDisplay();
   }

   private void UpdateDisplay()
   {
      var percent = Mathf.FloorToInt(_currentProgress * 100f);
      progressFill.fillAmount = _currentProgress;
      if (percent == _displayedPercent) return;
      progressText.text = $"{percent}%";
      _displayedPercent = percent;
   }
}
