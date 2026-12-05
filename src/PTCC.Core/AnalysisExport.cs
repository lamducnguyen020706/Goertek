using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
namespace Ptcc;
public static class AnalysisExport{
    public static void WriteXlsx(string path,IReadOnlyList<AnalysisRow> rows){
        using var file=File.Create(path);
        WriteXlsx(file,rows);
    }
    public static void WriteXlsx(Stream file,IReadOnlyList<AnalysisRow> rows){
        using var document=SpreadsheetDocument.Create(file,SpreadsheetDocumentType.Workbook);
        var wb=document.AddWorkbookPart();wb.Workbook=new Workbook();
        var ws=wb.AddNewPart<WorksheetPart>();var data=new SheetData();ws.Worksheet=new Worksheet(data);
        var sheets=wb.Workbook.AppendChild(new Sheets());sheets.Append(new Sheet{Id=wb.GetIdOfPart(ws),SheetId=1,Name="GTM"});
        void Row(IEnumerable<string?> values){
            var row=new Row();foreach(var value in values)row.Append(new Cell{DataType=CellValues.InlineString,InlineString=new InlineString(new Text(value??""){Space=SpaceProcessingModeValues.Preserve})});data.Append(row);
        }
        Row(["OccurrenceId","TaskId","WorkingDate","Shift","Assignee","Performer","FirstSubmittedUtc","Outcome","Note"]);
        foreach(var r in rows)Row([r.Slot.Id,r.Slot.Job.Id,r.Slot.Date.ToString("yyyy-MM-dd"),r.Slot.Shift,r.Slot.Job.Owner,r.Slot.Submission?.Performer,r.FirstSubmit?.ToUniversalTime().ToString("O"),r.Slot.Submission?.Outcome,r.Slot.Submission?.Note]);
        ws.Worksheet.Save();wb.Workbook.Save();
    }
}
