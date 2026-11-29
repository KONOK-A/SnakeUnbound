using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class OpeningCarrierArtTests
{
    private const string MainModulePath = "Assets/Games/MainModule/";

    [TestCase(0, "MachineGunItem", "MachineGun")]
    [TestCase(1, "ShootGunItem", "ShotGun")]
    [TestCase(2, "RocketGunItem", "RocketGun")]
    public void MarkerUsesEquippedWeaponArtAndPickupLegend(int index, string itemName, string equipmentName)
    {
        var hud = AssetDatabase.LoadAssetAtPath<GameObject>(MainModulePath + "UI/GamePanel/GamePanel.prefab");
        var marker = (OpeningCarrierMarker)new SerializedObject(hud.GetComponent<GamePanel>())
            .FindProperty("openingCarrierMarker").objectReferenceValue;
        Assert.That(marker, Is.Not.Null);

        var pickup = AssetDatabase.LoadAssetAtPath<GameObject>(MainModulePath + $"Views/Items/{itemName}/{itemName}.prefab");
        var pickupView = pickup.GetComponent<Pickup>();
        Assert.That(new SerializedObject(pickupView).FindProperty("equipName").stringValue, Is.EqualTo(equipmentName));

        var equipped = AssetDatabase.LoadAssetAtPath<GameObject>(
            MainModulePath + $"Views/Player/Equipment/Weapons/{equipmentName}/{equipmentName}.prefab");
        var weaponArt = equipped.GetComponent<WeaponBase>().GetComponent<SpriteRenderer>().sprite;
        Assert.That(weaponArt, Is.Not.Null);
        Assert.That(pickup.GetComponentsInChildren<SpriteRenderer>(true).Any(renderer => renderer.sprite == weaponArt), Is.True);

        var icons = new SerializedObject(marker).FindProperty("weapons");
        Assert.That(icons.arraySize, Is.EqualTo(3));
        var icon = icons.GetArrayElementAtIndex(index);
        Assert.That(icon.FindPropertyRelative("texture").objectReferenceValue, Is.EqualTo(weaponArt.texture));
        var swatch = hud.GetComponentsInChildren<Image>(true).Single(image => image.name == itemName + " color");
        Assert.That(icon.FindPropertyRelative("legendSwatch").objectReferenceValue, Is.EqualTo(swatch));
        Assert.That(marker.GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget), Is.True);

        var preview = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(hud));
        try
        {
            var previewMarker = preview.GetComponentInChildren<OpeningCarrierMarker>(true);
            var accent = (Image)new SerializedObject(previewMarker).FindProperty("accent").objectReferenceValue;
            Assert.That(accent.sprite, Is.Null);
            Assert.That(accent.material, Is.EqualTo(Graphic.defaultGraphicMaterial));
            accent.color = Color.clear;

            typeof(OpeningCarrierMarker).GetMethod("SetIcon", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(previewMarker, new object[] { index });

            Assert.That(accent.color, Is.EqualTo(swatch.color));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(preview);
        }
    }
}
