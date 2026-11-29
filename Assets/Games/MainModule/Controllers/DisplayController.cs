using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using XFABManager;
using XFGameFramework;

public class DisplayController : Controller
{
    private const string FullscreenKey = "MainModule.Display.Fullscreen";
    private const string MaximizedKey = "MainModule.Display.WindowMaximized";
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
    private Vector2Int _normalWindowSize;
    private FullScreenMode _windowMode = FullScreenMode.Windowed;
    private Coroutine _watchWindow;
    private double _resolutionRequestDeadline;
    private int _resolutionRequestFrame;
    private bool _requestChangesMode;
    private FullScreenMode _resolutionRequestMode;

    private FullScreenMode RequestedMode => IsFullscreen ? FullScreenMode.FullScreenWindow : _windowMode;
    private Vector2Int RequestedSize => IsFullscreen ? DesktopSize : _normalWindowSize;

    public override void OnInit()
    {
        if (!IsSupported) return;

        _useNativeWindow = !Application.isEditor && !Application.isBatchMode;
        ReadDisplay();
        var nativeMaximized = _useNativeWindow && GetWindowMode(Screen.fullScreenMode) == FullScreenMode.MaximizedWindow;
        var previousSize = _useNativeWindow && !Screen.fullScreen && !nativeMaximized ? ClientSize : DefaultWindowSize;
        IsFullscreen = PlayerPrefs.GetInt(FullscreenKey, _useNativeWindow && Screen.fullScreen ? 1 : 0) == 1;
        _normalWindowSize = FitWindow(new Vector2Int(PlayerPrefs.GetInt(WidthKey, previousSize.x),
            PlayerPrefs.GetInt(HeightKey, previousSize.y)));
        WindowSize = _normalWindowSize;
        if (_useNativeWindow && Application.platform == RuntimePlatform.WindowsPlayer
            && PlayerPrefs.GetInt(MaximizedKey, nativeMaximized ? 1 : 0) == 1)
            _windowMode = FullScreenMode.MaximizedWindow;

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
        if (!fullscreen)
        {
            _normalWindowSize = FitWindow(_normalWindowSize);
            if (_windowMode == FullScreenMode.Windowed) WindowSize = _normalWindowSize;
        }
        Commit();
    }

    public void SetWindowSize(Vector2Int size)
    {
        if (_useNativeWindow) SyncNativeWindow();
        if (IsFullscreen || size == WindowSize || !Fits(size, _windowLimit)) return;

        _windowMode = FullScreenMode.Windowed;
        WindowSize = _normalWindowSize = size;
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
        var nativeMode = Screen.fullScreenMode;
        var nativeSize = ClientSize;
        var mode = RequestedMode;
        if (_resolutionRequestDeadline == 0 && MatchesResolution(nativeMode, nativeSize, mode)) return;

        // Establish the normal window's bounds before maximizing, so the title-bar Restore button uses them.
        if (mode == FullScreenMode.MaximizedWindow && nativeMode != FullScreenMode.MaximizedWindow
            && !MatchesResolution(nativeMode, nativeSize, FullScreenMode.Windowed))
            mode = FullScreenMode.Windowed;

        RequestResolution(mode);
    }

    private void RequestResolution(FullScreenMode mode)
    {
        // Unity applies SetResolution after this frame. Wait for the requested size before sampling it again.
        _resolutionRequestFrame = Time.frameCount;
        _resolutionRequestMode = mode;
        _requestChangesMode = Screen.fullScreenMode != mode;
        _resolutionRequestDeadline = Time.realtimeSinceStartupAsDouble + 1d;
        var size = RequestedSize;
        Screen.SetResolution(size.x, size.y, mode);
    }

    private bool MatchesResolution(FullScreenMode mode, Vector2Int size, FullScreenMode expectedMode) =>
        mode == expectedMode && (mode == FullScreenMode.MaximizedWindow || size == RequestedSize);

    private IEnumerator WatchWindow()
    {
        var interval = new WaitForSecondsRealtime(.1f);
        while (true)
        {
            if (_resolutionRequestDeadline == 0) yield return interval;
            else yield return null;
            SyncNativeWindow();
        }
    }

    private void SyncNativeWindow()
    {
        var fullscreen = Screen.fullScreen;
        var nativeMode = Screen.fullScreenMode;
        var size = ClientSize;
        if (!IsWindowSize(size)) return;

        if (_resolutionRequestDeadline != 0)
        {
            var preparingMaximize = _resolutionRequestMode == FullScreenMode.Windowed
                && RequestedMode == FullScreenMode.MaximizedWindow;
            // Once Unity has had a frame to apply a size request, a later native resize may supersede it.
            var waitingForMode = _requestChangesMode && nativeMode != _resolutionRequestMode;
            if (!MatchesResolution(nativeMode, size, _resolutionRequestMode)
                && (preparingMaximize || waitingForMode || Time.frameCount == _resolutionRequestFrame)
                && Time.realtimeSinceStartupAsDouble < _resolutionRequestDeadline) return;
            _resolutionRequestDeadline = 0;

            if (preparingMaximize && nativeMode == FullScreenMode.Windowed)
            {
                RequestResolution(FullScreenMode.MaximizedWindow);
                return;
            }
        }

        var oldDesktop = DesktopSize;
        var oldLimit = _windowLimit;
        ReadDisplay();

        var modeChanged = IsFullscreen != fullscreen;
        IsFullscreen = fullscreen;
        var windowMode = GetWindowMode(nativeMode);
        if (modeChanged && !fullscreen && _windowMode == FullScreenMode.MaximizedWindow
            && windowMode != _windowMode)
        {
            // The OS shortcut can return to a normal window before Unity restores maximization.
            _normalWindowSize = FitWindow(_normalWindowSize);
            Commit();
            return;
        }

        var windowChanged = !fullscreen && (WindowSize != size || _windowMode != windowMode);
        if (windowChanged)
        {
            WindowSize = size;
            _windowMode = windowMode;
            if (_windowMode == FullScreenMode.Windowed) _normalWindowSize = size;
        }
        if (modeChanged || windowChanged) WritePreferences();

        if (fullscreen && (modeChanged || oldDesktop != DesktopSize)) ApplyResolution();
        if (modeChanged || windowChanged || oldDesktop != DesktopSize || oldLimit != _windowLimit)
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
        PlayerPrefs.SetInt(MaximizedKey, _windowMode == FullScreenMode.MaximizedWindow ? 1 : 0);
        PlayerPrefs.SetInt(WidthKey, _normalWindowSize.x);
        PlayerPrefs.SetInt(HeightKey, _normalWindowSize.y);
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
    private static FullScreenMode GetWindowMode(FullScreenMode nativeMode) =>
        Application.platform == RuntimePlatform.WindowsPlayer && nativeMode == FullScreenMode.MaximizedWindow
            ? FullScreenMode.MaximizedWindow : FullScreenMode.Windowed;
    private static bool IsWindowSize(Vector2Int size) => size.x >= 320 && size.y >= 180;
    private static bool Fits(Vector2Int size, Vector2Int limit) =>
        IsWindowSize(size) && size.x <= limit.x && size.y <= limit.y;
}
