using CanAssistant.Helpers;

namespace CanAssistant.Models;

public sealed class CanFrameRecord
{
    public DateTime Time { get; init; }
    public string Direction { get; init; } = "RX";
    public uint Channel { get; init; }
    public uint Id { get; init; }
    public bool IsExtended { get; init; }
    public bool IsRemote { get; init; }
    public byte Dlc { get; init; }
    public byte[] Data { get; init; } = [];
    public uint DeviceTimeStamp { get; init; }
    public bool TimeFlag { get; init; }

    public string TimeText => Time.ToString("HH:mm:ss.fff");
    public string ChannelText => Channel == 0 ? "CAN1" : "CAN2";
    public string IdText => IsExtended ? $"0x{Id:X8}" : $"0x{Id:X3}";
    public string FrameTypeText => $"{(IsExtended ? "扩展" : "标准")}{(IsRemote ? " 远程" : " 数据")}";
    public string DataText => IsRemote ? "远程帧" : HexUtil.ToHex(Data, Dlc);
    public string DirText => Direction;
}
