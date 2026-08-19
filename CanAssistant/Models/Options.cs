namespace CanAssistant.Models;

public sealed class UsbCanDeviceInfo
{
    public uint Index { get; init; }
    public string SerialNumber { get; init; } = string.Empty;
    public string HardwareType { get; init; } = string.Empty;
    public byte CanCount { get; init; }

    public string Display
    {
        get
        {
            var sn = string.IsNullOrWhiteSpace(SerialNumber) ? "未知序列号" : SerialNumber;
            var hw = string.IsNullOrWhiteSpace(HardwareType) ? "USBCAN" : HardwareType.Trim();
            return $"[{Index}] {hw}  SN:{sn}";
        }
    }

    public override string ToString() => Display;
}

public sealed class BaudRateOption
{
    public string Name { get; init; } = string.Empty;
    public byte Timing0 { get; init; }
    public byte Timing1 { get; init; }

    public override string ToString() => Name;

    public static IReadOnlyList<BaudRateOption> Presets { get; } =
    [
        new() { Name = "20 Kbps", Timing0 = 0x18, Timing1 = 0x1C },
        new() { Name = "33.33 Kbps", Timing0 = 0x09, Timing1 = 0x6F },
        new() { Name = "40 Kbps", Timing0 = 0x87, Timing1 = 0xFF },
        new() { Name = "50 Kbps", Timing0 = 0x09, Timing1 = 0x1C },
        new() { Name = "66.66 Kbps", Timing0 = 0x04, Timing1 = 0x6F },
        new() { Name = "80 Kbps", Timing0 = 0x83, Timing1 = 0xFF },
        new() { Name = "83.33 Kbps", Timing0 = 0x03, Timing1 = 0x6F },
        new() { Name = "100 Kbps", Timing0 = 0x04, Timing1 = 0x1C },
        new() { Name = "125 Kbps", Timing0 = 0x03, Timing1 = 0x1C },
        new() { Name = "200 Kbps", Timing0 = 0x81, Timing1 = 0xFA },
        new() { Name = "250 Kbps", Timing0 = 0x01, Timing1 = 0x1C },
        new() { Name = "400 Kbps", Timing0 = 0x80, Timing1 = 0xFA },
        new() { Name = "500 Kbps", Timing0 = 0x00, Timing1 = 0x1C },
        new() { Name = "666 Kbps", Timing0 = 0x80, Timing1 = 0xB6 },
        new() { Name = "800 Kbps", Timing0 = 0x00, Timing1 = 0x16 },
        new() { Name = "1000 Kbps", Timing0 = 0x00, Timing1 = 0x14 },
    ];
}

public sealed class NamedOption<T>
{
    public string Name { get; init; } = string.Empty;
    public T Value { get; init; } = default!;
    public override string ToString() => Name;
}
