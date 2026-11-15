using NUnit.Framework;
using TheLastArk.Data;
using UnityEngine;

public class EquipmentIconTests
{
    [Test]
    public void EveryEquipmentLoadsItsNamedSprite()
    {
        var equipment = EquipmentDatabase.GetAllEquipments();
        Assert.AreEqual(50, equipment.Count);
        foreach (var item in equipment)
        {
            var expected = Resources.Load<Sprite>("Icons/Equipment/" + item.equipmentID);
            Assert.IsNotNull(expected, item.equipmentID);
            Assert.AreSame(expected, item.icon, item.equipmentID);
        }
    }

    [TestCase("Equipment", 1)]
    [TestCase("Relic", 2)]
    [TestCase("Synergy", 3)]
    [TestCase("Status", 4)]
    [TestCase("Cycle", 5)]
    public void ResourceCategoryMatchesIconFolder(string folder, int category)
    {
        Assert.AreEqual(category, ResourceBrowser.IconCategory("Assets/Resources/Icons/" + folder + "/sample.png"));
        Assert.AreEqual(0, ResourceBrowser.IconCategory("Assets/Resources/Icons/" + folder + "Other/sample.png"));
    }
}
