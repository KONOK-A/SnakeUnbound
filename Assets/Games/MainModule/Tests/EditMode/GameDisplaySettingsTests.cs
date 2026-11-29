using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class GameDisplaySettingsTests
{
    [Test]
    public void SettingsPrefabWiresBothDisplayChoices()
    {
        const string path = "Assets/Games/MainModule/UI/SettingPanel/SettingPanel.prefab";
        var panel = AssetDatabase.LoadAssetAtPath<GameObject>(path)?.GetComponent<SettingPanel>();
        Assert.IsNotNull(panel);
        using var serialized = new SerializedObject(panel);
        var mode = (Dropdown)serialized.FindProperty("displayMode").objectReferenceValue;
        var size = (Dropdown)serialized.FindProperty("windowSize").objectReferenceValue;
        Assert.IsNotNull(mode);
        Assert.IsNotNull(size);
        Assert.IsInstanceOf<DisplayChoiceDropdown>(size);
        Assert.AreNotSame(mode, size);
        Assert.AreEqual(2, mode.options.Count);
        Assert.AreEqual("窗口", mode.options[0].text);
        Assert.AreEqual("无边框全屏", mode.options[1].text);
        Assert.IsNotNull(mode.template);
        Assert.IsNotNull(size.template);
        Assert.IsNotNull(serialized.FindProperty("windowSizeLabel").objectReferenceValue);
        Assert.IsNotNull(serialized.FindProperty("windowSizeArrow").objectReferenceValue);
    }

    [TestCase("SettingPanel")]
    [TestCase("Description")]
    public void DialogTextUsesTheCanvasPixelDensity(string panelName)
    {
        var path = $"Assets/Games/MainModule/UI/{panelName}/{panelName}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab);
        var labels = prefab.GetComponentsInChildren<Text>(true);
        Assert.IsNotEmpty(labels);
        foreach (var label in labels)
        {
            // Legacy Text rasterizes using the canvas scale, so extra transform scaling resamples its glyphs.
            Assert.That(label.rectTransform.lossyScale.x, Is.EqualTo(1f).Within(.01f), label.name);
            Assert.That(label.rectTransform.lossyScale.y, Is.EqualTo(1f).Within(.01f), label.name);
        }
    }

    [Test]
    public void FullscreenKeepsWindowSizeAcrossControllerReloadAndFallsBackForInvalidPreferences()
    {
        const string modeKey = "MainModule.Display.Fullscreen";
        const string maximizedKey = "MainModule.Display.WindowMaximized";
        const string widthKey = "MainModule.Display.WindowWidth";
        const string heightKey = "MainModule.Display.WindowHeight";
        var saved = new Dictionary<string, int?>();
        foreach (var key in new[] { modeKey, maximizedKey, widthKey, heightKey })
        {
            saved[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : null;
            PlayerPrefs.DeleteKey(key);
        }

        try
        {
            var controller = new DisplayController();
            controller.OnInit();
            var initialSize = controller.WindowSize;
            var sizes = new List<Vector2Int>();
            controller.GetWindowSizes(sizes);
            Assert.IsNotEmpty(sizes);
            var selectedSize = sizes[0];
            controller.SetWindowSize(selectedSize);
            controller.SetFullscreen(true);

            var reloaded = new DisplayController();
            reloaded.OnInit();
            Assert.IsTrue(reloaded.IsFullscreen);
            Assert.AreEqual(selectedSize, reloaded.WindowSize);
            reloaded.SetFullscreen(false);
            Assert.IsFalse(reloaded.IsFullscreen);
            Assert.AreEqual(selectedSize, reloaded.WindowSize);

            PlayerPrefs.SetInt(widthKey, -1);
            PlayerPrefs.SetInt(heightKey, int.MaxValue);
            var recovered = new DisplayController();
            recovered.OnInit();
            Assert.AreEqual(initialSize, recovered.WindowSize);
        }
        finally
        {
            foreach (var (key, value) in saved)
            {
                if (value.HasValue) PlayerPrefs.SetInt(key, value.Value);
                else PlayerPrefs.DeleteKey(key);
            }
            PlayerPrefs.Save();
        }
    }
}
