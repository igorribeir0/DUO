using System.IO.Compression;
using Duo.Api.Controllers;
using Duo.Api.Helpers;
using Xunit;

namespace Duo.Tests;

public sealed class PlanningReportTests
{
    [Theory]
    [InlineData(79,100,"ok")]
    [InlineData(80,100,"warning")]
    [InlineData(100,100,"limit")]
    [InlineData(120,100,"limit")]
    public void BudgetThreshold(int spent,int limit,string expected)
        => Assert.Equal(expected,BudgetRules.Status(spent,limit));

    [Fact]
    public void WorkbookStoresFormulaLikeTextAsString()
    {
        var report=new ReportsController.Report("2026-12",100m,20m,80m,
            new[]{new ReportsController.Row("2026-12-01","=1+1 & teste","Carteira","Outros","Despesa",20m)});
        using var zip=new ZipArchive(new MemoryStream(ReportsController.CreateWorkbook(report)),ZipArchiveMode.Read);
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        using var reader=new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml=System.Xml.Linq.XDocument.Parse(reader.ReadToEnd());
        System.Xml.Linq.XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        Assert.Empty(xml.Descendants(ns+"f"));
        Assert.Contains(xml.Descendants(ns+"t"),x=>x.Value=="=1+1 & teste");
        Assert.Contains(xml.Descendants(ns+"v"),x=>x.Value=="20");
    }
}