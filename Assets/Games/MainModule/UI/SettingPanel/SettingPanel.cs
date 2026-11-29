using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XFGameFramework;

public class SettingPanel : Panel
{
    [SerializeField]
    private Slider sliderSound;
    [SerializeField]
    private Slider sliderMusic;
    [SerializeField] private Text soundVolumePercent;
    [SerializeField] private Text musicVolumePercent;
    [SerializeField] private GameObject displayControls;
    [SerializeField] private Dropdown displayMode;
    [SerializeField] private DisplayChoiceDropdown windowSize;
    [SerializeField] private Text windowSizeLabel;
    [SerializeField] private GameObject windowSizeArrow;

    private AudioController AudioController => Module.LoadController<AudioController>();
    private DisplayController _display;
    private readonly List<Vector2Int> _windowSizes = new();
    private bool _choosingWindowSize;

    protected override void Awake()
    {
        base.Awake();
        displayMode.onValueChanged.AddListener(OnDisplayModeChanged);
        windowSize.onValueChanged.AddListener(OnWindowSizeChanged);
    }

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        var audio = AudioController;
        // 初始化只反映有效音量，不触发回调改写既有静音偏好。
        sliderSound.SetValueWithoutNotify(AudioPlayer.GetAuidoController(global::AudioController.SoundName).Mute ? 0 : audio.SoundVolume);
        sliderMusic.SetValueWithoutNotify(AudioPlayer.GetAuidoController(global::AudioController.MusicName).Mute ? 0 : audio.MusicVolume);
        soundVolumePercent.text = FormatVolumePercent(sliderSound.value);
        musicVolumePercent.text = FormatVolumePercent(sliderMusic.value);

        displayControls.SetActive(DisplayController.IsSupported);
        if (!DisplayController.IsSupported) return;

        if (_display != null) _display.Changed -= RefreshDisplayControls;
        _display = Module.LoadController<DisplayController>();
        _display.Changed += RefreshDisplayControls;
        RefreshDisplayControls();
    }

    protected override void OnDisable()
    {
        if (_display != null) _display.Changed -= RefreshDisplayControls;
        _display = null;
        base.OnDisable();
    }

    private void OnDisplayModeChanged(int value) => _display?.SetFullscreen(value == 1);

    private void OnWindowSizeChanged(int value)
    {
        if (_display == null || value < 0 || value >= _windowSizes.Count) return;

        _choosingWindowSize = true;
        try
        {
            _display.SetWindowSize(_windowSizes[value]);
        }
        finally
        {
            _choosingWindowSize = false;
        }
    }

    private void RefreshDisplayControls()
    {
        var fullscreen = _display.IsFullscreen;
        var wasOpen = windowSize.CloseOpenList();
        displayMode.SetValueWithoutNotify(fullscreen ? 1 : 0);
        windowSizeLabel.text = fullscreen ? "全屏分辨率" : "窗口尺寸";
        windowSize.interactable = !fullscreen;
        windowSizeArrow.SetActive(!fullscreen);
        windowSize.ClearOptions();
        _windowSizes.Clear();

        if (fullscreen)
        {
            windowSize.options.Add(new Dropdown.OptionData(FormatSize(_display.DesktopSize)));
        }
        else
        {
            _display.GetWindowSizes(_windowSizes);
            foreach (var size in _windowSizes) windowSize.options.Add(new Dropdown.OptionData(FormatSize(size)));
            windowSize.SetValueWithoutNotify(_windowSizes.IndexOf(_display.WindowSize));
        }

        windowSize.RefreshShownValue();
        if (wasOpen && !fullscreen && !_choosingWindowSize) windowSize.ShowUpdatedList();
    }

    private static string FormatSize(Vector2Int size) => $"{size.x} × {size.y}";

    private static string FormatVolumePercent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

    public void OnSliderSoundValueChange(float v)
    {
        AudioController.SoundVolume = v;
        AudioPlayer.GetAuidoController(global::AudioController.SoundName).Mute = v <= 0;
        soundVolumePercent.text = FormatVolumePercent(v);
    }

    public void OnSliderMusicValueChange(float v)
    {
        AudioController.MusicVolume = v;
        AudioPlayer.GetAuidoController(global::AudioController.MusicName).Mute = v <= 0;
        musicVolumePercent.text = FormatVolumePercent(v);
    }
}
