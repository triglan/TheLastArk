using NUnit.Framework;
using TheLastArk.Data;

public class ResourceTooltipTests
{
    [Test]
    public void EquipmentTooltipUsesGameStatsAndSynthesisNames()
    {
        var item = EquipmentDatabase.GetEquipment("Greatsword");
        string text = ResourceBrowser.EquipmentTooltip(item);
        StringAssert.Contains(item.equipmentName, text);
        StringAssert.Contains("공격력 +6", text);
        StringAssert.Contains("이전 단계: 롱소드", text);
        StringAssert.Contains("특대검", text);
        StringAssert.Contains("룬 대검", text);
    }

    [Test]
    public void StatusTooltipOnlyShowsVerifiedDescription()
    {
        StringAssert.Contains("출혈", ResourceBrowser.StatusDescription(EffectType.Bleed));
        Assert.AreEqual("효과 정보 미연결", ResourceBrowser.StatusDescription(EffectType.Blockade));
    }
}
