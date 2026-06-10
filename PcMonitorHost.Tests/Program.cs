using System.Globalization;
using System.Text;
using PcMonitorHost;

RunSerialPacketFormatterTests();
Console.WriteLine("PcMonitorHost.Tests: OK");

static void RunSerialPacketFormatterTests()
{
    var sample = new HardwareSample
    {
        CpuUsagePercent = 24.7f,
        CpuTempC = 57.3f,
        CpuPhysicalCores = 8,
        CpuLogicalThreads = 16,
        CpuThreadLoads = new[] { 10f, 7f, 12f, 9f, 35f, 42f, 28f, 19f },
        RamUsagePercent = 46.2f,
        RamUsedGb = 7.4f,
        RamTotalGb = 31.9f,
        VirtualMemoryUsagePercent = 52.8f,
        VirtualMemoryUsedGb = 18.2f,
        VirtualMemoryTotalGb = 34.5f,
        GpuUsagePercent = 31.8f,
        GpuTempC = 62.1f,
        GpuMemoryUsagePercent = 18.2f,
        GpuMemoryUsedGb = 2.1f,
        GpuMemoryTotalGb = 11.0f,
        NetDownloadMBps = 12.8f,
        NetUploadMBps = 2.4f,
        DiskUsages = new[] { new DiskUsageSample("C:", 61f), new DiskUsageSample("Data D", 24f) },
        TotalPowerW = 262.3f
    };

    string packet = SerialPacketFormatter.BuildDataPacket(
        sample,
        displaySleepRequested: true,
        debugAlertRequested: true,
        tempAlertRequested: true);

    Assert(packet.StartsWith("DATA;", StringComparison.Ordinal), "Packet must start with DATA.");
    Assert(packet.Contains(";id=1;", StringComparison.Ordinal), "Packet must include display sleep flag.");
    Assert(packet.Contains(";oa=1;", StringComparison.Ordinal), "Packet must include overload alert flag.");
    Assert(packet.Contains(";ta=1;", StringComparison.Ordinal), "Packet must include temperature alert flag.");
    Assert(packet.Contains(";mp=52.8;mu=18.2;mt=34.5;", StringComparison.Ordinal), "Packet must include virtual memory values.");
    Assert(packet.Contains(";ds=C:61,DATA:24;", StringComparison.Ordinal), "Disk labels must be normalized.");

    int crcIndex = packet.LastIndexOf(";crc=", StringComparison.Ordinal);
    Assert(crcIndex > 0, "Packet must include CRC.");

    string payload = packet[..crcIndex];
    string actualCrc = packet[(crcIndex + 5)..];
    string expectedCrc = Crc16Ccitt(payload).ToString("X4", CultureInfo.InvariantCulture);
    Assert(actualCrc == expectedCrc, $"CRC mismatch. Expected {expectedCrc}, got {actualCrc}.");
}

static ushort Crc16Ccitt(string text)
{
    byte[] bytes = Encoding.ASCII.GetBytes(text);
    ushort crc = 0xFFFF;
    foreach (byte value in bytes)
    {
        crc ^= (ushort)(value << 8);
        for (int bit = 0; bit < 8; bit++)
        {
            crc = (crc & 0x8000) != 0
                ? (ushort)((crc << 1) ^ 0x1021)
                : (ushort)(crc << 1);
        }
    }

    return crc;
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
