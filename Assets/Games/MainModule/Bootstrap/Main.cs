using System.Collections;
using UnityEngine;
using XFABManager;
using XFGameFramework;

public class Main : MonoBehaviour
{
    [SerializeField] private LoadingPanel loadingPanel;
    [SerializeField] private Canvas startupBackground;
    [SerializeField] private Font settingsInputFont;

    private IEnumerator Start()
    {
        var overlay = LoadingPanel.Current ? LoadingPanel.Current : Instantiate(loadingPanel);
        overlay.KeepStartupBackground(startupBackground);
        yield return ReadyMainModuleRes(overlay);

        // Prepare the settings input glyphs before the interactive menu and its transitions.
        if (settingsInputFont)
        {
            var pixelSize = Mathf.Max(1, Mathf.RoundToInt(28f * Screen.height / 1080f));
            settingsInputFont.RequestCharactersInTexture("0123456789.,-", pixelSize, FontStyle.Bold);
        }

        while (true)
        {
            var request = ModuleManager.StartUpModule<MainModule>();
            yield return request;
            if (string.IsNullOrEmpty(request.error)) yield break;

            Debug.LogError($"Could not start MainModule: {request.error}");
            if (ModuleManager.GetModule<MainModule>() != null) ModuleManager.CloseModule<MainModule>();
            overlay.BeginWait();
            yield return overlay.WaitForRetry("游戏启动失败");
            overlay.BeginWait();
        }
    }

    private static IEnumerator ReadyMainModuleRes(LoadingPanel overlay)
    {
        while (true)
        {
            overlay.BeginWait();
            var request = AssetBundleManager.ReadyRes("MainModule");
            yield return request;

            if (string.IsNullOrEmpty(request.error)) yield break;

            Debug.LogError($"Could not prepare MainModule resources: {request.error}");
            yield return overlay.WaitForRetry("游戏资源准备失败");
        }
    }
}

