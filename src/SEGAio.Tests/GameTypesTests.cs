using SEGAio.Models;

namespace SEGAio.Tests;

public class GameTypesTests
{
    private static readonly string[] ExpectedIds =
    [
        "chusan", "mai2", "mu3", "chuni", "idac", "idz", "ekt", "sekito", "diva",
        "apm3", "carol", "cm", "cxb", "fgo", "kemono", "mercury", "swdc", "tokyo",
        "hodzero",
    ];

    [Fact]
    public void All_Has19GameTypes()
    {
        Assert.Equal(19, GameTypes.All.Count);
    }

    [Fact]
    public void All_IdsMatchExpectedSet()
    {
        var actual = GameTypes.All.Select(g => g.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var expected = ExpectedIds.OrderBy(id => id, StringComparer.Ordinal).ToList();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void All_SectionsSortedByNameOrdinal()
    {
        foreach (var gt in GameTypes.All)
        {
            var names = gt.Sections.Select(s => s.Name).ToList();
            var sorted = names.OrderBy(n => n, StringComparer.Ordinal).ToList();
            Assert.Equal(sorted, names);
        }
    }

    [Fact]
    public void Hodzero_ExistsWithExpectedDetectFile()
    {
        var hodzero = GameTypes.FindById("hodzero");
        Assert.NotNull(hodzero);
        Assert.Equal("hodzerohook.dll", hodzero.DetectFile);
        Assert.Equal("Hodzero", hodzero.Label);
        Assert.Equal("Hodzero-Win64-Shipping", hodzero.GameProcess);
        Assert.Contains("gun", hodzero.Sections.Select(s => s.Name));
        Assert.Contains("hodzeroio", hodzero.Sections.Select(s => s.Name));
    }

    [Fact]
    public void FindById_FindsKnownAndReturnsNullForUnknown()
    {
        Assert.Equal("chusan", GameTypes.FindById("chusan")?.Id);
        Assert.Equal("mai2", GameTypes.FindById("MAI2")?.Id);
        Assert.Null(GameTypes.FindById("no-such-game"));
    }

    [Fact]
    public void FindByFile_FindsByDetectFileAndReturnsNullForUnknown()
    {
        Assert.Equal("hodzero", GameTypes.FindByFile("hodzerohook.dll")?.Id);
        Assert.Equal("chusan", GameTypes.FindByFile("chusanApp.exe")?.Id);
        Assert.Null(GameTypes.FindByFile("no-such-hook.dll"));
    }

    [Fact]
    public void SortedByLabel_IsAscending()
    {
        var sorted = GameTypes.SortedByLabel;
        Assert.Equal(19, sorted.Count);
        for (var i = 1; i < sorted.Count; i++)
        {
            // SortedByLabel 的既定实现为 OrdinalIgnoreCase 排序
            Assert.True(
                StringComparer.OrdinalIgnoreCase.Compare(sorted[i - 1].Label, sorted[i].Label) <= 0,
                $"Labels out of order: {sorted[i - 1].Label} > {sorted[i].Label}");
        }
    }
}
