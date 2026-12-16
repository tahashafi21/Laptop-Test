using System.Net;
using System.Text;

namespace LaptopInspector;

public static class ReportExporter
{
    public static void WriteHtml(InspectionReport report, string path)
    {
        var html = new StringBuilder();
        html.Append("<!doctype html><html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>");
        html.Append("<title>Laptop Inspector Report</title><style>");
        html.Append("body{font:14px Segoe UI,Arial;background:#101722;color:#e8eef6;margin:0;padding:28px}main{max-width:1200px;margin:auto}h1,h2{color:#5bd3b2}h1{margin-bottom:4px}.muted{color:#9baabd}.score{display:inline-block;background:#1f3a38;border:1px solid #34796d;padding:14px 20px;border-radius:12px;font-size:26px;color:#72e0bf;margin:14px 0}table{border-collapse:collapse;width:100%;margin:12px 0 28px;background:#172231}th,td{padding:9px 11px;text-align:left;border-bottom:1px solid #334358;vertical-align:top}th{background:#26364a;color:#fff;position:sticky;top:0}tr:nth-child(even){background:#1b2939}.warning{color:#f4d276}.bad{color:#ff9c91}.good{color:#83e1b8}.section{margin-top:30px}.pill{border-radius:8px;padding:3px 8px;background:#2c3c51}.footer{margin-top:36px;border-top:1px solid #334358;padding-top:14px;color:#9baabd;font-size:12px}@media print{body{background:#fff;color:#111;padding:12px}h1,h2{color:#176e5b}table{background:#fff}th{background:#e8eef2;color:#111}td,th{border-color:#ccc}tr:nth-child(even){background:#f5f7f8}.score{color:#176e5b;background:#eef8f5}}</style></head><body><main>");
        html.Append($"<h1>Laptop Inspector report</h1><p class='muted'>Created {E(report.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"))} · Computer {E(report.ComputerName)} · Device {E(report.MachineLabel)}</p>");
        html.Append($"<div class='score'>{report.Score}/100 <span style='font-size:13px'>heuristic inspection score</span></div><p class='muted'>{E(report.ScoreNotes)}</p>");
        AppendTable(html, "Hardware and system findings", report.Rows);
        AppendTable(html, "Recent Windows event history", report.EventHistory);
        html.Append("<section class='section'><h2>Physical inspection checklist</h2><ul>");
        foreach (string item in report.Checklist) html.Append($"<li>{E(item)}</li>");
        html.Append("</ul></section>");
        html.Append("<p class='footer'>This report is an aid to inspection, not a certification. Some sensors and reliability counters depend on hardware, firmware, drivers and Windows permissions. Display gamut and physical condition require separate measurement or manual inspection.</p></main></body></html>");
        File.WriteAllText(path, html.ToString(), new UTF8Encoding(true));
    }

    private static void AppendTable(StringBuilder html, string heading, List<InfoRow> rows)
    {
        html.Append($"<section class='section'><h2>{E(heading)}</h2><table><thead><tr><th>Category</th><th>Item</th><th>Value</th><th>Status</th><th>Notes</th></tr></thead><tbody>");
        foreach (var row in rows)
        {
            string css = row.Status.Equals("Bad", StringComparison.OrdinalIgnoreCase) ? "bad" :
                row.Status.Equals("Good", StringComparison.OrdinalIgnoreCase) ? "good" :
                (row.Status.Equals("Warning", StringComparison.OrdinalIgnoreCase) || row.Status.Equals("Check", StringComparison.OrdinalIgnoreCase)) ? "warning" : "";
            html.Append($"<tr><td>{E(row.Category)}</td><td>{E(row.Item)}</td><td>{E(row.Value)}</td><td class='{css}'>{E(row.Status)}</td><td>{E(row.Notes)}</td></tr>");
        }
        if (rows.Count == 0) html.Append("<tr><td colspan='5'>No data recorded.</td></tr>");
        html.Append("</tbody></table></section>");
    }

    private static string E(string value) => WebUtility.HtmlEncode(value ?? "");

    public static void WritePdf(InspectionReport report, string path)
    {
        var lines = new List<string>
        {
            "LAPTOP INSPECTOR - INSPECTION REPORT",
            $"Generated: {report.CreatedAt:yyyy-MM-dd HH:mm:ss}",
            $"Computer: {report.ComputerName}",
            $"Device: {report.MachineLabel}",
            $"Heuristic inspection score: {report.Score}/100",
            ToPdfText(report.ScoreNotes),
            "",
            "HARDWARE AND SYSTEM FINDINGS"
        };
        foreach (var row in report.Rows)
            AddWrapped(lines, $"[{row.Category}] {row.Item}: {row.Value} | {row.Status}. {row.Notes}", 105);
        lines.Add("");
        lines.Add("RECENT WINDOWS EVENT HISTORY");
        foreach (var row in report.EventHistory)
            AddWrapped(lines, $"[{row.Item}] {row.Value} | {row.Status}", 105);
        lines.Add("");
        lines.Add("PHYSICAL INSPECTION CHECKLIST (checked items)");
        foreach (var item in report.Checklist) AddWrapped(lines, "[x] " + item, 105);
        lines.Add("");
        AddWrapped(lines, "Important: Some sensor and SMART information depends on device firmware, drivers and permissions. Display gamut and physical condition require calibrated measurements or manual inspection. This report is not a certification.", 105);

        const int linesPerPage = 54;
        var pages = lines.Chunk(linesPerPage).Select(x => x.ToArray()).ToList();
        if (pages.Count == 0) pages.Add(new[] { "Laptop Inspector report" });
        int pageCount = pages.Count;
        int firstPageObject = 4;
        int objectCount = 3 + pageCount * 2;
        var objects = new string[objectCount + 1];
        var kids = new StringBuilder();
        for (int i = 0; i < pageCount; i++)
        {
            int pageObject = firstPageObject + i * 2;
            int contentObject = pageObject + 1;
            kids.Append($"{pageObject} 0 R ");
            string content = BuildPageContent(pages[i]);
            int contentLength = Encoding.ASCII.GetByteCount(content);
            objects[pageObject] = $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentObject} 0 R >>";
            objects[contentObject] = $"<< /Length {contentLength} >>\nstream\n{content}\nendstream";
        }
        objects[1] = "<< /Type /Catalog /Pages 2 0 R >>";
        objects[2] = $"<< /Type /Pages /Kids [{kids}] /Count {pageCount} >>";
        objects[3] = "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>";

        using var stream = new MemoryStream();
        WriteAscii(stream, "%PDF-1.4\n%LaptopInspector\n");
        var offsets = new long[objectCount + 1];
        for (int i = 1; i <= objectCount; i++)
        {
            offsets[i] = stream.Position;
            WriteAscii(stream, $"{i} 0 obj\n{objects[i]}\nendobj\n");
        }
        long xrefOffset = stream.Position;
        WriteAscii(stream, $"xref\n0 {objectCount + 1}\n0000000000 65535 f \n");
        for (int i = 1; i <= objectCount; i++) WriteAscii(stream, $"{offsets[i]:D10} 00000 n \n");
        WriteAscii(stream, $"trailer\n<< /Size {objectCount + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF");
        File.WriteAllBytes(path, stream.ToArray());
    }

    private static string BuildPageContent(IEnumerable<string> lines)
    {
        var content = new StringBuilder("BT\n/F1 9 Tf\n48 800 Td\n13 TL\n");
        foreach (string line in lines)
            content.Append('(').Append(PdfEscape(ToPdfText(line))).Append(") Tj T*\n");
        content.Append("ET");
        return content.ToString();
    }

    private static void AddWrapped(List<string> lines, string value, int width)
    {
        string text = ToPdfText(value);
        while (text.Length > width)
        {
            int split = text.LastIndexOf(' ', width);
            if (split < 30) split = width;
            lines.Add(text[..split]);
            text = "  " + text[(split < text.Length && text[split] == ' ' ? split + 1 : split)..];
        }
        lines.Add(text);
    }

    private static string ToPdfText(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            if (c is >= ' ' and <= '~') result.Append(c);
            else if (c is '\r' or '\n' or '\t') result.Append(' ');
            else result.Append('?');
        }
        return result.ToString();
    }

    private static string PdfEscape(string value) => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    private static void WriteAscii(Stream stream, string value) => stream.Write(Encoding.ASCII.GetBytes(value));
}
