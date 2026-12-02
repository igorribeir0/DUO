using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using Duo.Api.Helpers;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController,Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[Route("api/reports")]
[EnableRateLimiting("membership")]
public sealed class ReportsController(DuoDbContext db):ControllerBase
{
    public sealed record Row(string Date,string Description,string Wallet,string Category,string Type,decimal Amount);
    public sealed record Report(string Month,decimal Income,decimal Expenses,decimal Result,IReadOnlyList<Row> Rows);

    private async Task<Report?> Load(Guid id,string? month,CancellationToken ct)
    {
        if(!FinanceCalendar.TryGetMonth(month,out var start,out var end,out var reference))return null;
        var query=db.Transactions.AsNoTracking().Where(t=>t.UserId==id && t.Wallet.UserId==id && t.IsConfirmed &&
            t.TransactionDate>=start && t.TransactionDate<end &&
            (t.Type==TransactionType.Income || t.Type==TransactionType.Expense || t.Type==TransactionType.CardBillPayment));
        var data=await query.OrderBy(t=>t.TransactionDate).ThenBy(t=>t.Id).Take(10001)
            .Select(t=>new{t.TransactionDate,t.Description,Wallet=t.Wallet.Name,Category=t.Type==TransactionType.CardBillPayment?"Faturas de cartao":
                t.Category!=null && (t.Category.UserId==id || (t.Category.UserId==null && t.Category.IsDefault))?t.Category.Name:"Sem categoria",t.Type,t.Amount})
            .ToListAsync(ct);
        if(data.Count>10000)return null;
        var income=data.Where(t=>t.Type==TransactionType.Income).Sum(t=>t.Amount);
        var expense=data.Where(t=>t.Type!=TransactionType.Income).Sum(t=>t.Amount);
        return new Report(reference,income,expense,income-expense,data.Select(t=>new Row(
            FinanceCalendar.FromUtc(t.TransactionDate).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
            t.Description,t.Wallet,t.Category,t.Type==TransactionType.Income?"Receita":"Despesa",t.Amount)).ToList());
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery]string? month,CancellationToken ct)
    {
        var id=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(id==null)return Unauthorized();
        var report=await Load(id.Value,month,ct);
        return report==null?BadRequest(new{message="Mes invalido ou relatorio acima de 10.000 registros."}):Ok(report);
    }

    [HttpGet("xlsx")]
    public async Task<IActionResult> Excel([FromQuery]string? month,CancellationToken ct)
    {
        var id=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(id==null)return Unauthorized();
        var report=await Load(id.Value,month,ct);
        if(report==null)return BadRequest(new{message="Mes invalido ou relatorio acima de 10.000 registros."});
        return File(CreateWorkbook(report),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "duo-relatorio-"+report.Month+".xlsx");
    }

    // Minimal OOXML workbook: strings are inline strings, never interpreted as formulas.
    public static byte[] CreateWorkbook(Report report)
    {
        using var buffer=new MemoryStream();
        using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true))
        {
            void Part(string name,string value)
            {
                using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));
                writer.Write(value);
            }
            Part("[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Part("_rels/.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Part("xl/workbook.xml","<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Relatorio\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Part("xl/_rels/workbook.xml.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            const string ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            using var xml=XmlWriter.Create(zip.CreateEntry("xl/worksheets/sheet1.xml").Open(),new XmlWriterSettings{Encoding=new UTF8Encoding(false),CloseOutput=true});
            xml.WriteStartElement("worksheet",ns);xml.WriteStartElement("sheetData",ns);
            int n=0;
            void WriteRow(params object[] values)
            {
                xml.WriteStartElement("row",ns);xml.WriteAttributeString("r",(++n).ToString(CultureInfo.InvariantCulture));
                for(int i=0;i<values.Length;i++)
                {
                    xml.WriteStartElement("c",ns);xml.WriteAttributeString("r",((char)('A'+i)).ToString()+n);
                    if(values[i] is decimal amount)
                    {xml.WriteElementString("v",ns,amount.ToString(CultureInfo.InvariantCulture));}
                    else
                    {
                        xml.WriteAttributeString("t","inlineStr");xml.WriteStartElement("is",ns);xml.WriteStartElement("t",ns);
                        xml.WriteAttributeString("xml","space","http://www.w3.org/XML/1998/namespace","preserve");
                        xml.WriteString(string.Concat((values[i].ToString()??"").EnumerateRunes().Where(r=>r.Value>0xFFFF || XmlConvert.IsXmlChar((char)r.Value)).Select(r=>r.ToString())));
                        xml.WriteEndElement();xml.WriteEndElement();
                    }
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
            WriteRow("DUO - relatorio de caixa",report.Month);
            WriteRow("Receitas",report.Income);WriteRow("Despesas",report.Expenses);WriteRow("Resultado",report.Result);
            WriteRow("Data","Descricao","Carteira","Categoria","Tipo","Valor BRL");
            foreach(var row in report.Rows)WriteRow(row.Date,row.Description,row.Wallet,row.Category,row.Type,row.Amount);
            xml.WriteEndElement();xml.WriteEndElement();
        }
        return buffer.ToArray();
    }
}