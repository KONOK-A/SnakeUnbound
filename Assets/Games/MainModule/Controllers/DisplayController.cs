using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using XFABManager;
using XFGameFramework;

public class DisplayController : Controller
{
    private const string FullscreenKey = "MainModule.Display.Fullscreen";
    private const string WidthKey = "MainModule.Display.WindowWidth";
    private const string HeightKey = "MainModule.Display.WindowHeight";
    private static readonly Vector2Int DefaultWindowSize = new(1280, 720);
    private static readonly Vector2Int[] WindowPresets =
    {
        new(640, 360), new(800, 450), new(960, 540), new(1280, 720), new(1600, 900),
        new(1920, 1080), new(2560, 1440), new(3200, 1800), new(3840, 2160)
    };

    public static bool IsSupported => Application.isEditor || Application.platform is
        RuntimePlatform.WindowsPlayer or RuntimePlatform.OSXPlayer or RuntimePlatform.LinuxPlayer;

    public bool IsFullscreen { get; private set; }
    public Vector2Int WindowSize { get; private set; }
    public Vector2Int DesktopSize { get; private set; }
    public event Action Changed;

    private bool _useNativeWindow;
    private Vector2Int _windowLimit;
    private Coroutine _watchWindow;
    private double _resolutionRequestDeadline;

    public override void OnInit()
    {
        if (!IsSupported) return;

        _useNativeWindow = !Application.isEditor && !Application.isBatchMode;
        ReadDisplay();
        var previousSize = _useNativeWindow && !Screen.fullScreen ? ClientSize : DefaultWindowSize;
        IsFullscreen = PlayerPrefs.GetInt(FullscreenKey, _useNativeWindow && Screen.fullScreen ? 1 : 0) == 1;
        WindowSize = FitWindow(new Vector2Int(PlayerPrefs.GetInt(WidthKey, previousSize.x),
            PlayerPrefs.GetInt(HeightKey, previousSize.y)));

        if (!_useNativeWindow) return;
        ApplyResolution();
        _watchWindow = CoroutineStarter.Start(WatchWindow());
        Application.quitting += SaveOnQuit;
    }

    public override void OnExit()
    {
        Application.quitting -= SaveOnQuit;
        CoroutineStarter.Stop(_watchWindow);
        _watchWindow = null;
    }

    public void GetWindowSizes(List<Vector2Int> sizes)
    {
        sizes.Clear();
        foreach (var preset in WindowPresets)
            if (Fits(preset, _windowLimit)) sizes.Add(preset);

        // Keep a size created by dragging selectable, even when it isn't a preset.
        if (!sizes.Contains(WindowSize)) sizes.Add(WindowSize);
    }

    public void SetFullscreen(bool fullscreen)
    {
        if (_useNativeWindow) SyncNativeWindow();
        if (IsFullscreen == fullscreen) return;

        IsFullscreen = fullscreen;
        if (!fullscreen) WindowSize = FitWindow(WindowSize);
        Commit();
    }

    public void SetWindowSize(Vector2Int size)
    {
        if (_useNativeWindow) SyncNativeWindow();
        if (IsFullscreen || size == WindowSize || !Fits(size, _windowLimit)) return;

        WindowSize = size;
        Commit();
    }

    private void Commit()
    {
        ApplyResolution();
        WritePreferences();
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    private void ApplyResolution()
    {
        if (!_useNativeWindow) return;
        var size = IsFullscreen ? DesktopSize : WindowSize;
        var mode = IsFullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        if (_resolutionRequestDeadline == 0 && Screen.fullScreenMode == mode && ClientSize == size) return;

        // Unity applies SetResolution after this frame. Wait for the requested size before sampling it again.
        _resolutionRequestDeadline = Time.realtimeSinceStartupAsDouble + 1d;
        Screen.SetResolution(size.x, size.y, mode);
    }

    private IEnumerator WatchWindow()
    {
        var interval = new WaitForSecondsRealtime(.25f);
        while (true)
        {
            yield return interval;
            SyncNativeWindow();
        }
    }

    private void SyncNativeWindow()
    {
        var fullscreen = Screen.fullScreen;
        var size = ClientSize;
        if (!IsWindowSize(size)) return;

        if (_resolutionRequestDeadline != 0)
        {
            var requestedSize = IsFullscreen ? DesktopSize : WindowSize;
            if ((fullscreen != IsFullscreen || size != requestedSize)
                && Time.realtimeSinceStartupAsDouble < _resolutionRequestDeadline) return;
            _resolutionRequestDeadline = 0;
        }

        var oldDesktop = DesktopSize;
        var oldLimit = _windowLimit;
        ReadDisplay();

        var modeChanged = IsFullscreen != fullscreen;
        var sizeChanged = !fullscreen && WindowSize != size;
        if (modeChanged || sizeChanged)
        {
            IsFullscreen = fullscreen;
            if (sizeChanged) WindowSize = size;
            WritePreferences();
        }

        if (fullscreen && (modeChanged || oldDesktop != DesktopSize)) ApplyResolution();
        if (modeChanged || sizeChanged || oldDesktop != DesktopSize || oldLimit != _windowLimit)
            Changed?.Invoke();
    }

    private void SaveOnQuit()
    {
        SyncNativeWindow();
        WritePreferences();
        PlayerPrefs.Save();
    }

    private void WritePreferences()
    {
        PlayerPrefs.SetInt(FullscreenKey, IsFullscreen ? 1 : 0);
        PlayerPrefs.SetInt(WidthKey, WindowSize.x);
        PlayerPrefs.SetInt(HeightKey, WindowSize.y);
    }

    private void ReadDisplay()
    {
        var display = Screen.mainWindowDisplayInfo;
        var desktop = new Vector2Int(display.width, display.height);
        if (!IsWindowSize(desktop))
        {
            var resolution = Screen.currentResolution;
            desktop = new Vector2Int(resolution.width, resolution.height);
        }

        DesktopSize = IsWindowSize(desktop) ? desktop : new Vector2Int(1920, 1080);
        var workSize = display.workArea.size;
        if (!IsWindowSize(workSize)) workSize = DesktopSize;
        // Leave room for the native frame and title bar inside the monitor's work area.
        _windowLimit = new Vector2Int(Mathf.Max(320, workSize.x - 32), Mathf.Max(180, workSize.y - 64));
    }

    private Vector2Int FitWindow(Vector2Int size)
    {
        if (!IsWindowSize(size)) size = DefaultWindowSize;
        if (Fits(size, _windowLimit)) return size;

        for (var i = WindowPresets.Length - 1; i >= 0; i--)
            if (Fits(WindowPresets[i], _windowLimit)) return WindowPresets[i];

        return Vector2Int.Min(WindowPresets[0], _windowLimit);
    }

    private static Vector2Int ClientSize => new(Screen.width, Screen.height);
    private static bool IsWindowSize(Vector2Int size) => size.x >= 320 && size.y >= 180;
    private static bool Fits(Vector2Int size, Vector2Int limit) =>
        IsWindowSize(size) && size.x <= limit.x && size.y <= limit.y;
}
