using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LaptopInspector;

public static class Diagnostics
{
    private static readonly object CpuLock = new();
    private static ulong _previousIdle;
    private static ulong _previousKernel;
    private static ulong _previousUser;
    private static bool _hasCpuSample;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeFileTime { public uint Low; public uint High; public ulong Value => ((ulong)High << 32) | Low; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private class MemoryStatusEx
    {
        public uint Length = (uint)Marshal.SizeOf<MemoryStatusEx>();
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out NativeFileTime idle, out NativeFileTime kernel, out NativeFileTime user);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx buffer);

    private static List<Dictionary<string, object?>> Query(string scope, string query)
    {
        var rows = new List<Dictionary<string, object?>>();
        try
        {
            using var searcher = new ManagementObjectSearcher(scope, query);
            using var results = searcher.Get();
            foreach (ManagementObject obj in results)
            {
                using (obj)
                {
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    foreach (PropertyData property in obj.Properties)
                    {
                        object? value = property.Value;
                        if (value is Array array) value = array;
                        row[property.Name] = value;
                    }
                    rows.Add(row);
                }
            }
        }
        catch { }
        return rows;
    }

    private static string Q(string scope, string query, string property, string fallback = "Not available")
    {
        var row = Query(scope, query).FirstOrDefault();
        return row != null && row.TryGetValue(property, out var value) && value != null
            ? Convert.ToString(value) ?? fallback : fallback;
    }

    private static long L(object? value)
    {
        try { return Convert.ToInt64(value); } catch { return 0; }
    }

    private static string Gb(long bytes) => bytes <= 0 ? "Not available" : $"{bytes / 1073741824d:0.0} GB";

    private static string Decode(object? value)
    {
        if (value is not ushort[] chars) return "";
        return new string(chars.Where(x => x != 0).Select(x => (char)x).ToArray()).Trim();
    }

    public static List<InfoRow> GetAll()
    {
        var rows = new List<InfoRow>();
        void Add(string category, string item, string value, string status = "Info", string notes = "") =>
            rows.Add(new InfoRow(category, item, value, status, notes));

        var computer = Query(@"root\cimv2", "SELECT Manufacturer,Model,TotalPhysicalMemory FROM Win32_ComputerSystem").FirstOrDefault();
        Add("Device", "Manufacturer", Read(computer, "Manufacturer"));
        Add("Device", "Model", Read(computer, "Model"));
        Add("Device", "Serial number", Q(@"root\cimv2", "SELECT SerialNumber FROM Win32_BIOS", "SerialNumber"), "Check", "Compare with chassis label and purchase invoice.");
        Add("Device", "System UUID", Q(@"root\cimv2", "SELECT UUID FROM Win32_ComputerSystemProduct", "UUID"));
        Add("Device", "Motherboard", Q(@"root\cimv2", "SELECT Product FROM Win32_BaseBoard", "Product"));
        Add("BIOS", "Version", Q(@"root\cimv2", "SELECT SMBIOSBIOSVersion FROM Win32_BIOS", "SMBIOSBIOSVersion"));
        Add("BIOS", "Release date", Q(@"root\cimv2", "SELECT ReleaseDate FROM Win32_BIOS", "ReleaseDate"));
        Add("BIOS", "BIOS serial", Q(@"root\cimv2", "SELECT SerialNumber FROM Win32_BIOS", "SerialNumber"));
        Add("System", "Windows", Q(@"root\cimv2", "SELECT Caption FROM Win32_OperatingSystem", "Caption"));
        Add("System", "Build", Q(@"root\cimv2", "SELECT BuildNumber FROM Win32_OperatingSystem", "BuildNumber"));
        Add("System", "Architecture", Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit");
        Add("System", "Uptime", TimeSpan.FromMilliseconds(Environment.TickCount64).ToString(@"d\.hh\:mm\:ss"));
        Add("System", "Last boot", Q(@"root\cimv2", "SELECT LastBootUpTime FROM Win32_OperatingSystem", "LastBootUpTime"));
        Add("System", "Windows activation", GetActivation());

        foreach (var cpu in Query(@"root\cimv2", "SELECT Name,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed,L2CacheSize,L3CacheSize FROM Win32_Processor"))
        {
            Add("CPU", "Name", Read(cpu, "Name", "Unknown"));
            Add("CPU", "Cores / Threads", $"{Read(cpu, "NumberOfCores")} / {Read(cpu, "NumberOfLogicalProcessors")}");
            Add("CPU", "Max clock", $"{Read(cpu, "MaxClockSpeed")} MHz");
            Add("CPU", "L2 / L3 cache", $"{Read(cpu, "L2CacheSize")} KB / {Read(cpu, "L3CacheSize")} KB");
        }

        long installedBytes = L(computer?.GetValueOrDefault("TotalPhysicalMemory"));
        Add("Memory", "Installed RAM", Gb(installedBytes));
        foreach (var module in Query(@"root\cimv2", "SELECT Capacity,Speed,ConfiguredClockSpeed,Manufacturer,PartNumber,DeviceLocator FROM Win32_PhysicalMemory"))
        {
            long capacity = L(module.GetValueOrDefault("Capacity"));
            Add("Memory", Read(module, "DeviceLocator", "Module"),
                $"{Gb(capacity)} • {Read(module, "Speed")} MHz (configured {Read(module, "ConfiguredClockSpeed")}) • {Read(module, "Manufacturer")} • {Read(module, "PartNumber")}");
        }

        foreach (var gpu in Query(@"root\cimv2", "SELECT Name,DriverVersion,DriverDate,AdapterRAM,VideoProcessor FROM Win32_VideoController"))
            Add("Graphics", Read(gpu, "Name", "GPU"),
                $"VRAM reported: {Gb(L(gpu.GetValueOrDefault("AdapterRAM")))} • Driver {Read(gpu, "DriverVersion")} • {Read(gpu, "VideoProcessor")}",
                "Info", "AdapterRAM may be inaccurate for modern GPUs. Dedicated and shared memory are not always reported consistently.");

        foreach (var adapter in Query(@"root\cimv2", "SELECT Description,MACAddress,NetEnabled,Speed FROM Win32_NetworkAdapter WHERE PhysicalAdapter=True"))
            Add("Network", Read(adapter, "Description", "Adapter"),
                $"Enabled: {Read(adapter, "NetEnabled")} • MAC: {Read(adapter, "MACAddress")} • Speed: {Read(adapter, "Speed")}");

        foreach (var disk in Query(@"root\cimv2", "SELECT DeviceID,Model,Size,InterfaceType,MediaType,Status FROM Win32_DiskDrive"))
            Add("Storage", Read(disk, "DeviceID", "Disk"),
                $"{Read(disk, "Model")} • {Gb(L(disk.GetValueOrDefault("Size")))} • {Read(disk, "InterfaceType")} • {Read(disk, "MediaType")} • Status {Read(disk, "Status")}");

        foreach (var monitor in Query(@"root\wmi", "SELECT ManufacturerName,ProductCodeID,SerialNumberID,UserFriendlyName,YearOfManufacture,WeekOfManufacture,Active FROM WmiMonitorID"))
            Add("Display EDID", Decode(monitor.GetValueOrDefault("UserFriendlyName")),
                $"Vendor {Decode(monitor.GetValueOrDefault("ManufacturerName"))} • Product {Decode(monitor.GetValueOrDefault("ProductCodeID"))} • Serial {Decode(monitor.GetValueOrDefault("SerialNumberID"))} • Year {Read(monitor, "YearOfManufacture")} • Active {Read(monitor, "Active")}",
                "Check", "EDID identifies the panel; it does not measure color gamut, brightness or response time.");

        foreach (var battery in Query(@"root\cimv2", "SELECT Name,PNPDeviceID,Status FROM Win32_Battery"))
            Add("Battery", Read(battery, "Name", "Battery"), $"Status {Read(battery, "Status")} • {Read(battery, "PNPDeviceID")}");

        AddBatteryRows(rows);
        AddDiskReliabilityRows(rows);
        AddSecurityRows(rows);
        return rows;
    }

    private static string Read(Dictionary<string, object?>? row, string property, string fallback = "Not available")
    {
        if (row == null || !row.TryGetValue(property, out var value) || value == null) return fallback;
        return Convert.ToString(value) ?? fallback;
    }

    private static void AddBatteryRows(List<InfoRow> rows)
    {
        try
        {
            var staticData = Query(@"root\wmi", "SELECT DesignedCapacity,CycleCount FROM BatteryStaticData").FirstOrDefault();
            var fullData = Query(@"root\wmi", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity").FirstOrDefault();
            long design = L(staticData?.GetValueOrDefault("DesignedCapacity"));
            long current = L(fullData?.GetValueOrDefault("FullChargedCapacity"));
            if (design > 0) rows.Add(new("Battery", "Design capacity", $"{design:N0} mWh"));
            if (current > 0) rows.Add(new("Battery", "Full charge capacity", $"{current:N0} mWh"));
            if (design > 0 && current > 0)
            {
                int health = (int)Math.Round(current * 100d / design);
                rows.Add(new("Battery", "Estimated health", $"{health}% • Wear {100 - health}%", health >= 80 ? "Good" : health >= 65 ? "Warning" : "Bad", "Estimate from firmware-reported capacity; not a calibrated battery test."));
            }
            else rows.Add(new("Battery", "Estimated health", "Not available", "Check", "Firmware did not expose both capacities. Generate a Windows battery report for additional details."));
            rows.Add(new("Battery", "Cycle count", staticData?.GetValueOrDefault("CycleCount") == null ? "Not available" : Read(staticData, "CycleCount")));
        }
        catch { rows.Add(new("Battery", "Capacity health", "Not available", "Check", "Battery WMI data unavailable.")); }
    }

    private static void AddDiskReliabilityRows(List<InfoRow> rows)
    {
        const string script = "$ErrorActionPreference='SilentlyContinue'; Get-PhysicalDisk | ForEach-Object { $d=$_; $r=$d | Get-StorageReliabilityCounter; [pscustomobject]@{Name=$d.FriendlyName; Health=$d.HealthStatus; Media=$d.MediaType; Temperature=$r.Temperature; Wear=$r.Wear; Hours=$r.PowerOnHours; ReadErrors=$r.ReadErrorsTotal; WriteErrors=$r.WriteErrorsTotal; ReadUncorrected=$r.ReadErrorsUncorrected; WriteUncorrected=$r.WriteErrorsUncorrected} } | ConvertTo-Json -Compress";
        try
        {
            string output = RunPowerShell(script, 9000);
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(output) ? "[]" : output);
            var items = document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().ToList()
                : new List<JsonElement> { document.RootElement };
            foreach (var item in items)
            {
                string name = J(item, "Name");
                rows.Add(new("SSD SMART", name, $"Health {J(item, "Health")} • {J(item, "Media")}"));
                rows.Add(new("SSD SMART", name + " • Wear", J(item, "Wear"), "Check", "Percentage used / wear is vendor and driver dependent."));
                rows.Add(new("SSD SMART", name + " • Temperature", J(item, "Temperature"), "Info", "°C when exposed by firmware."));
                rows.Add(new("SSD SMART", name + " • Power-on hours", J(item, "Hours")));
                rows.Add(new("SSD SMART", name + " • Read / write errors", $"{J(item, "ReadErrors")} / {J(item, "WriteErrors")}"));
                rows.Add(new("SSD SMART", name + " • Uncorrected errors", $"{J(item, "ReadUncorrected")} / {J(item, "WriteUncorrected")}", "Check"));
            }
            if (items.Count == 0) rows.Add(new("SSD SMART", "Reliability counters", "Unavailable", "Check", "Controller, driver or Windows may not expose counters. Use the SSD vendor utility for a full SMART/self-test report."));
        }
        catch { rows.Add(new("SSD SMART", "Reliability counters", "Unavailable", "Check", "Windows Storage reliability counters unavailable.")); }
    }

    private static void AddSecurityRows(List<InfoRow> rows)
    {
        rows.Add(new("Security", "Secure Boot", GetSecureBoot(), "Check", "May be unavailable on legacy BIOS systems."));
        rows.Add(new("Security", "TPM", Q(@"root\cimv2\security\microsofttpm", "SELECT IsEnabled_InitialValue FROM Win32_Tpm", "IsEnabled_InitialValue")));
        try
        {
            const string script = "$ErrorActionPreference='SilentlyContinue'; $d=Get-MpComputerStatus; $f=Get-NetFirewallProfile; [pscustomobject]@{AntivirusEnabled=$d.AntivirusEnabled; RealTimeProtection=$d.RealTimeProtectionEnabled; SignatureUpdated=$d.AntivirusSignatureLastUpdated; FirewallEnabled=(($f | Where-Object {$_.Enabled -eq $false}).Count -eq 0); FirewallProfiles=(($f | ForEach-Object { $_.Name + ':' + $_.Enabled }) -join ', ')} | ConvertTo-Json -Compress";
            string output = RunPowerShell(script, 7000);
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(output) ? "{}" : output);
            var root = document.RootElement;
            string antivirus = J(root, "AntivirusEnabled");
            string realtime = J(root, "RealTimeProtection");
            rows.Add(new("Security", "Microsoft Defender", antivirus, antivirus.Equals("True", StringComparison.OrdinalIgnoreCase) ? "Good" : "Check", "Availability/status reported by Windows Security cmdlets."));
            rows.Add(new("Security", "Real-time protection", realtime, realtime.Equals("True", StringComparison.OrdinalIgnoreCase) ? "Good" : "Warning"));
            rows.Add(new("Security", "Firewall", J(root, "FirewallEnabled"), J(root, "FirewallEnabled").Equals("True", StringComparison.OrdinalIgnoreCase) ? "Good" : "Warning", J(root, "FirewallProfiles")));
            rows.Add(new("Security", "AV signature updated", J(root, "SignatureUpdated")));
        }
        catch { rows.Add(new("Security", "Defender / Firewall", "Status unavailable", "Check", "Windows Security PowerShell cmdlets were unavailable or access was restricted.")); }
        rows.Add(new("Security", "BitLocker", GetBitLockerStatus(), "Check", "May require administrator access; status is reported per system volume when available."));
    }

    private static string GetBitLockerStatus()
    {
        try
        {
            string output = RunPowerShell("$ErrorActionPreference='SilentlyContinue'; Get-BitLockerVolume -MountPoint $env:SystemDrive | Select-Object -ExpandProperty ProtectionStatus | Out-String", 6000).Trim();
            return string.IsNullOrWhiteSpace(output) ? "Unavailable" : output;
        }
        catch { return "Unavailable"; }
    }

    private static string GetSecureBoot()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
            return Convert.ToString(key?.GetValue("UEFISecureBootEnabled")) == "1" ? "Enabled" : "Disabled / unsupported";
        }
        catch { return "Unavailable"; }
    }

    private static string GetActivation()
    {
        string status = Q(@"root\cimv2", "SELECT LicenseStatus FROM SoftwareLicensingProduct WHERE PartialProductKey IS NOT NULL", "LicenseStatus");
        return status == "1" ? "Licensed" : status == "Not available" ? "Unknown" : $"License status code {status}";
    }

    private static string J(JsonElement element, string key) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ToString() : "Unavailable";

    private static string RunPowerShell(string script, int timeoutMilliseconds)
    {
        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var start = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-ExecutionPolicy");
        start.ArgumentList.Add("Bypass");
        start.ArgumentList.Add("-EncodedCommand");
        start.ArgumentList.Add(encoded);
        using var process = Process.Start(start);
        if (process == null) return "";
        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeoutMilliseconds))
        {
            try { process.Kill(true); } catch { }
            return "";
        }
        Task.WaitAll(outputTask, errorTask);
        return outputTask.Result.Trim();
    }

    public static TelemetrySnapshot GetTelemetry()
    {
        double? cpu = GetCpuPercent();
        double? ram = null, ramUsed = null, ramTotal = null;
        try
        {
            var memory = new MemoryStatusEx();
            if (GlobalMemoryStatusEx(memory) && memory.TotalPhys > 0)
            {
                ram = Math.Clamp(memory.MemoryLoad, 0, 100);
                ramTotal = memory.TotalPhys / 1073741824d;
                ramUsed = (memory.TotalPhys - memory.AvailPhys) / 1073741824d;
            }
        }
        catch { }
        double? gpu = GetGpuPercent();
        var (cpuTemp, gpuTemp) = GetTemperatures();
        return new TelemetrySnapshot(DateTime.Now, cpu, gpu, ram, cpuTemp, gpuTemp, ramUsed, ramTotal);
    }

    private static double? GetCpuPercent()
    {
        try
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;
            lock (CpuLock)
            {
                ulong currentIdle = idle.Value, currentKernel = kernel.Value, currentUser = user.Value;
                if (!_hasCpuSample)
                {
                    _previousIdle = currentIdle; _previousKernel = currentKernel; _previousUser = currentUser; _hasCpuSample = true;
                    return null;
                }
                ulong idleDelta = currentIdle - _previousIdle;
                ulong kernelDelta = currentKernel - _previousKernel;
                ulong userDelta = currentUser - _previousUser;
                _previousIdle = currentIdle; _previousKernel = currentKernel; _previousUser = currentUser;
                ulong total = kernelDelta + userDelta;
                return total == 0 ? 0 : Math.Clamp((total - Math.Min(idleDelta, total)) * 100d / total, 0, 100);
            }
        }
        catch { return null; }
    }

    private static double? GetGpuPercent()
    {
        try
        {
            var rows = Query(@"root\cimv2", "SELECT Name,UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine");
            var values = rows.Where(x => Read(x, "Name").Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                .Select(x => double.TryParse(Read(x, "UtilizationPercentage"), out var value) ? value : 0).ToList();
            if (values.Count == 0) return null;
            return Math.Clamp(values.Max(), 0, 100);
        }
        catch { return null; }
    }

    private static (double? Cpu, double? Gpu) GetTemperatures()
    {
        double? cpu = null, gpu = null;
        // Optional LibreHardwareMonitor/OpenHardwareMonitor WMI providers, when installed and enabled.
        foreach (string scope in new[] { @"root\LibreHardwareMonitor", @"root\OpenHardwareMonitor" })
        {
            foreach (var sensor in Query(scope, "SELECT Name,Value,SensorType FROM Sensor WHERE SensorType='Temperature'"))
            {
                if (!double.TryParse(Read(sensor, "Value"), out double value) || value < 0 || value > 150) continue;
                string name = Read(sensor, "Name");
                if (name.Contains("GPU", StringComparison.OrdinalIgnoreCase)) gpu = gpu.HasValue ? Math.Max(gpu.Value, value) : value;
                else if (name.Contains("CPU", StringComparison.OrdinalIgnoreCase) || name.Contains("Core", StringComparison.OrdinalIgnoreCase)) cpu = cpu.HasValue ? Math.Max(cpu.Value, value) : value;
            }
            if (cpu.HasValue || gpu.HasValue) break;
        }
        if (!cpu.HasValue)
        {
            foreach (var zone in Query(@"root\wmi", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
            {
                double raw = 0;
                try { raw = Convert.ToDouble(zone.GetValueOrDefault("CurrentTemperature")); } catch { }
                double celsius = raw / 10d - 273.15d;
                if (celsius >= 0 && celsius <= 120) cpu = cpu.HasValue ? Math.Max(cpu.Value, celsius) : celsius;
            }
        }
        return (cpu, gpu);
    }

    public static List<InfoRow> GetRecentErrors()
    {
        const string script = "$ErrorActionPreference='SilentlyContinue'; Get-WinEvent -FilterHashtable @{LogName=@('System','Application'); Level=@(1,2,3); StartTime=(Get-Date).AddDays(-30)} -MaxEvents 40 | Select-Object @{n='Time';e={$_.TimeCreated.ToString('yyyy-MM-dd HH:mm:ss')}},LogName,Id,LevelDisplayName,ProviderName,@{n='Message';e={($_.Message -replace '\\s+',' ').Substring(0,[Math]::Min(300,($_.Message -replace '\\s+',' ').Length))}} | ConvertTo-Json -Compress";
        var result = new List<InfoRow>();
        try
        {
            string output = RunPowerShell(script, 12000);
            if (string.IsNullOrWhiteSpace(output))
                return new() { new("Event history", "Recent warnings/errors", "Unavailable", "Check", "Windows Event Log query returned no data or access was restricted.") };
            using var document = JsonDocument.Parse(output);
            var events = document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().ToList() : new List<JsonElement> { document.RootElement };
            foreach (var item in events)
            {
                string level = J(item, "LevelDisplayName");
                result.Add(new InfoRow("Event history", $"{J(item, "Time")} • {J(item, "LogName")} • ID {J(item, "Id")}",
                    $"{J(item, "ProviderName")}: {J(item, "Message")}", level.Equals("Error", StringComparison.OrdinalIgnoreCase) ? "Warning" : "Check", level));
            }
            if (result.Count == 0) result.Add(new("Event history", "Recent warnings/errors", "No matching recent events", "Good", "No System/Application warnings or errors were returned for the last 30 days."));
        }
        catch { result.Add(new("Event history", "Recent warnings/errors", "Unavailable", "Check", "Could not read Windows Event Logs.")); }
        return result;
    }

    public static string BatteryReport()
    {
        try
        {
            string path = Path.Combine(Path.GetTempPath(), "LaptopInspector-battery.html");
            try { if (File.Exists(path)) File.Delete(path); } catch { }
            var start = new ProcessStartInfo("powercfg.exe") { UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add("/batteryreport");
            start.ArgumentList.Add("/output");
            start.ArgumentList.Add(path);
            using var process = Process.Start(start);
            if (process != null && !process.WaitForExit(12000))
            {
                try { process.Kill(true); } catch { }
                return "";
            }
            return File.Exists(path) ? path : "";
        }
        catch { return ""; }
    }

    public static string QuickCpuTest(int seconds = 4)
    {
        var watch = Stopwatch.StartNew();
        long checksum = 0;
        while (watch.Elapsed.TotalSeconds < Math.Clamp(seconds, 1, 10))
            for (int i = 1; i < 20000; i++) checksum += (long)Math.Sqrt(i * 123.456);
        return $"Bounded CPU arithmetic run completed in {watch.Elapsed.TotalSeconds:0.0}s • checksum {checksum:N0}";
    }

    public static string MemoryIntegrityTest(int megabytes = 32)
    {
        megabytes = Math.Clamp(megabytes, 8, 64);
        var watch = Stopwatch.StartNew();
        byte[] buffer = new byte[megabytes * 1024 * 1024];
        var span = buffer.AsSpan();
        span.Fill(0xA5);
        for (int i = 0; i < span.Length; i += 4096)
            if (span[i] != 0xA5) return $"Memory verification failed at byte {i:N0}.";
        span.Fill(0x5A);
        for (int i = 0; i < span.Length; i += 4096)
            if (span[i] != 0x5A) return $"Memory verification failed at byte {i:N0}.";
        return $"{megabytes} MB temporary memory pattern test passed in {watch.Elapsed.TotalSeconds:0.0}s. This is not a substitute for an offline full RAM test.";
    }

    public static string StorageQuickTest(string? directory = null, int megabytes = 64)
    {
        megabytes = Math.Clamp(megabytes, 16, 128);
        directory = string.IsNullOrWhiteSpace(directory) ? Path.GetTempPath() : directory;
        string path = Path.Combine(directory, $"LaptopInspector-storage-test-{Guid.NewGuid():N}.tmp");
        byte[] writeBuffer = new byte[1024 * 1024];
        byte[] readBuffer = new byte[1024 * 1024];
        RandomNumberGenerator.Fill(writeBuffer);
        var watch = Stopwatch.StartNew();
        try
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, writeBuffer.Length, FileOptions.SequentialScan))
            {
                for (int i = 0; i < megabytes; i++) stream.Write(writeBuffer, 0, writeBuffer.Length);
                stream.Flush(true);
            }
            double writeSeconds = Math.Max(0.001, watch.Elapsed.TotalSeconds);
            watch.Restart();
            long bytesRead = 0;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, readBuffer.Length, FileOptions.SequentialScan))
            {
                int read;
                while ((read = stream.Read(readBuffer, 0, readBuffer.Length)) > 0)
                {
                    if (!readBuffer.AsSpan(0, read).SequenceEqual(writeBuffer.AsSpan(0, read)))
                        return $"Temporary-file verification failed after {bytesRead:N0} bytes read.";
                    bytesRead += read;
                }
            }
            double readSeconds = Math.Max(0.001, watch.Elapsed.TotalSeconds);
            return $"Temporary-file sequential test passed • {bytesRead / 1048576d:0} MB verified • write {megabytes / writeSeconds:0} MB/s • read {bytesRead / 1048576d / readSeconds:0} MB/s. Results depend on cache, power mode and background activity.";
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }
}
