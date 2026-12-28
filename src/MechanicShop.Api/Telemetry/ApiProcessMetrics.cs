using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace MechanicShop.Api.Telemetry;

/// <summary>
/// Exposes process CPU time and working-set memory for local performance analysis.
/// </summary>
internal static class ApiProcessMetrics
{
    public const string MeterName = "MechanicShop.Api.Process";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly ObservableCounter<double> CpuTime =
        Meter.CreateObservableCounter("mechanicshop.process.cpu.time", ReadCpuTimeSeconds, unit: "s");
    private static readonly ObservableGauge<long> WorkingSet =
        Meter.CreateObservableGauge("mechanicshop.process.memory.working_set", ReadWorkingSetBytes, unit: "By");

    public static void Register()
    {
        _ = CpuTime;
        _ = WorkingSet;
    }

    private static double ReadCpuTimeSeconds()
    {
        using var process = Process.GetCurrentProcess();
        return process.TotalProcessorTime.TotalSeconds;
    }

    private static long ReadWorkingSetBytes()
    {
        using var process = Process.GetCurrentProcess();
        return process.WorkingSet64;
    }
}
