namespace LaptopInspector;

public sealed record InfoRow(string Category, string Item, string Value, string Status = "Info", string Notes = "");

public sealed class InspectionReport
{
    public int SchemaVersion { get; set; } = 3;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string ComputerName { get; set; } = Environment.MachineName;
    public string MachineLabel { get; set; } = Environment.MachineName;
    public int Score { get; set; }
    public string ScoreNotes { get; set; } = "Heuristic estimate based on available diagnostics; not a certified condition rating.";
    public List<InfoRow> Rows { get; set; } = new();
    public List<InfoRow> EventHistory { get; set; } = new();
    public List<string> Checklist { get; set; } = new();
}

public sealed record TelemetrySnapshot(
    DateTime Timestamp,
    double? CpuPercent,
    double? GpuPercent,
    double? RamPercent,
    double? CpuTemperatureC,
    double? GpuTemperatureC,
    double? RamUsedGb,
    double? RamTotalGb);
