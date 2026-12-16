# Laptop Inspector 3.0

A portable-oriented Windows 10/11 laptop inspection utility built with .NET 10 WinForms.

## Included features

- Modern dark dashboard with a heuristic inspection score and key hardware findings.
- Live CPU and RAM usage plus GPU 3D-engine utilization where Windows exposes the relevant counters.
- CPU/GPU temperature display when a supported sensor provider is available. The app checks optional LibreHardwareMonitor/OpenHardwareMonitor WMI data and Windows ACPI thermal zones; `N/A` is shown when a sensor is not exposed.
- Hardware inventory: device model/serial, BIOS, Windows, CPU, RAM modules, graphics adapters, storage devices, network adapters and display EDID.
- Battery capacity/health estimate, wear estimate, cycle count where firmware reports it, and Windows battery report generation.
- SSD reliability counters where Windows Storage and the drive/controller expose them, plus a bounded temporary-file sequential read/write check.
- RAM pattern verification using a small temporary allocation and a launcher for Windows Memory Diagnostic.
- Short CPU arithmetic test, fullscreen display color patterns and keyboard event tester.
- Recent Application/System event warnings and errors from the last 30 days, and security checks for Secure Boot, TPM, Defender, real-time protection, firewall and BitLocker status when available.
- Compare the current laptop with up to four saved JSON inspection reports.
- Heuristic score and PDF, HTML and JSON export.
- User confirmation before CPU, RAM, SSD or restart-required tests.
- Self-contained, single-file Windows x64 publishing configuration for carrying the EXE on a USB drive.

## Important diagnostic limits

- CPU/GPU temperature sensors are not universally exposed through Windows. `N/A` does not mean the temperature is zero. Optional LibreHardwareMonitor/OpenHardwareMonitor WMI sensor data may be used if installed and configured.
- GPU utilization depends on the Windows GPU performance counters being available. Some driver versions may not expose them.
- Battery health is estimated from firmware-reported full-charge and design capacity. Cycle count may be unavailable. The application does not force deep discharge/recharge cycles.
- SSD health, wear, temperature, hours and error counts depend on the controller, driver and Windows Storage reliability interfaces. This is not a raw vendor NVMe/SATA diagnostic or endurance test.
- The SSD quick test writes and deletes a temporary 64 MB file on the system temp drive. The CPU test is capped at six seconds; the RAM test allocates 32 MB. These are brief checks, not long burn-in tests.
- Windows Memory Diagnostic is an offline system utility and may require a restart. The app asks before opening it.
- Display EDID identifies the panel but cannot measure sRGB coverage, brightness, contrast or response time. A colorimeter or verified panel-specific measurement is needed for those values.
- The inspection score is a transparent heuristic based on available data, not a certified quality, safety or resale valuation.
- Event log/security availability can depend on Windows edition, permissions and installed security products.
- The program does not bypass BIOS passwords, device locks, BitLocker, enterprise enrollment or ownership controls. Confirm ownership and de-registration with the seller.

## Build the portable EXE on Windows

Install the .NET 10 SDK. Open PowerShell in this folder and run:

```powershell
.\build-windows.ps1
```

The executable is created at `publish\LaptopInspector.exe`. It is self-contained for Windows x64 and does not require the .NET runtime to be installed separately. Copy that EXE to a USB drive. The project targets the supported .NET 10 LTS release rather than .NET 8, whose support ended on November 10, 2026.

Manual build command:

```powershell
dotnet restore .\LaptopInspector.csproj
dotnet publish .\LaptopInspector.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish
```

## Build with GitHub Actions

Push the project folder to a GitHub repository and run the **Build Windows EXE** workflow from the Actions tab. It publishes a Windows x64 single-file executable and uploads it as an artifact named `LaptopInspector-win-x64`.


## Automated Windows build

GitHub Actions builds a self-contained Windows x64 single-file executable on pushes to `main` and on manual workflow dispatch. Download `LaptopInspector-win-x64` from the workflow run's Artifacts section.
