using System.Runtime.InteropServices;
using CanAssistant.Models;
using CanAssistant.Native;

namespace CanAssistant.Services;

public sealed class ReceivedCanFrame
{
    public uint Channel { get; init; }
    public uint Id { get; init; }
    public bool IsExtended { get; init; }
    public bool IsRemote { get; init; }
    public byte Dlc { get; init; }
    public byte[] Data { get; init; } = [];
    public uint DeviceTimeStamp { get; init; }
    public bool TimeFlag { get; init; }
}

public sealed class CanBusService : IDisposable
{
    public const uint DeviceType = ControlCanNative.VCI_USBCAN2;
    private const int ReceiveCapacity = 2500;

    private readonly object _sync = new();
    private readonly ControlCanNative.VCI_CAN_OBJ[] _rxBuffer = new ControlCanNative.VCI_CAN_OBJ[ReceiveCapacity];
    private CancellationTokenSource? _cts;
    private Task? _rxTask;
    private bool _disposed;

    public bool IsOpen { get; private set; }
    public uint DeviceIndex { get; private set; }
    public uint CanIndex { get; private set; }
    public byte WorkMode { get; private set; }
    public string SerialNumber { get; private set; } = string.Empty;
    public string HardwareType { get; private set; } = string.Empty;
    public string FirmwareVersion { get; private set; } = string.Empty;

    public event Action<IReadOnlyList<ReceivedCanFrame>>? FramesReceived;
    public event Action<string>? DeviceLost;
    public event Action<string>? ErrorOccurred;

    /// <summary>
    /// 仅应在独立探测进程中调用。无设备时 ControlCAN.dll 可能原生崩溃。
    /// </summary>
    public static IReadOnlyList<UsbCanDeviceInfo> FindDevicesNative()
    {
        const int max = 50;
        var size = Marshal.SizeOf<ControlCanNative.VCI_BOARD_INFO>();
        var ptr = Marshal.AllocHGlobal(size * max);
        try
        {
            unsafe
            {
                new Span<byte>((void*)ptr, size * max).Clear();
            }

            var count = ControlCanNative.VCI_FindUsbDevice2(ptr);
            if (count is > max or 0)
                return [];

            var list = new List<UsbCanDeviceInfo>((int)count);
            for (var i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<ControlCanNative.VCI_BOARD_INFO>(ptr + i * size);
                list.Add(new UsbCanDeviceInfo
                {
                    Index = (uint)i,
                    SerialNumber = info.SerialNumber.Trim(),
                    HardwareType = info.HardwareType.Trim(),
                    CanCount = info.can_Num
                });
            }
            return list;
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    public void Open(uint deviceIndex, uint canIndex, byte timing0, byte timing1, byte mode)
    {
        lock (_sync)
        {
            EnsureNotDisposed();
            if (IsOpen)
                throw new InvalidOperationException("设备已打开。");

            var ret = ControlCanNative.VCI_OpenDevice(DeviceType, deviceIndex, 0);
            ThrowIfFailed(ret, "打开设备失败");

            try
            {
                var cfg = new ControlCanNative.VCI_INIT_CONFIG
                {
                    AccCode = 0,
                    AccMask = 0xFFFFFFFF,
                    Filter = 1,
                    Timing0 = timing0,
                    Timing1 = timing1,
                    Mode = mode
                };

                ret = ControlCanNative.VCI_InitCAN(DeviceType, deviceIndex, canIndex, ref cfg);
                ThrowIfFailed(ret, "初始化 CAN 失败");

                ret = ControlCanNative.VCI_ClearBuffer(DeviceType, deviceIndex, canIndex);
                ThrowIfFailed(ret, "清空缓冲区失败");

                ret = ControlCanNative.VCI_StartCAN(DeviceType, deviceIndex, canIndex);
                ThrowIfFailed(ret, "启动 CAN 失败");

                var board = new ControlCanNative.VCI_BOARD_INFO();
                if (ControlCanNative.VCI_ReadBoardInfo(DeviceType, deviceIndex, ref board) == ControlCanNative.StatusOk)
                {
                    SerialNumber = board.SerialNumber.Trim();
                    HardwareType = board.HardwareType.Trim();
                    FirmwareVersion = $"V{(board.fw_Version >> 8) & 0xFF}.{board.fw_Version & 0xFF:D2}";
                }

                DeviceIndex = deviceIndex;
                CanIndex = canIndex;
                WorkMode = mode;
                IsOpen = true;
            }
            catch
            {
                ControlCanNative.VCI_CloseDevice(DeviceType, deviceIndex);
                throw;
            }
        }

        _cts = new CancellationTokenSource();
        _rxTask = Task.Factory.StartNew(() => ReceiveLoop(_cts.Token), _cts.Token,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public void Close()
    {
        var cts = _cts;
        _cts = null;
        if (cts is not null)
        {
            cts.Cancel();
            try { _rxTask?.Wait(500); } catch { /* ignore */ }
            cts.Dispose();
        }
        _rxTask = null;

        lock (_sync)
        {
            if (!IsOpen)
                return;
            try
            {
                ControlCanNative.VCI_CloseDevice(DeviceType, DeviceIndex);
            }
            catch
            {
                /* ignore */
            }
            IsOpen = false;
            SerialNumber = string.Empty;
            HardwareType = string.Empty;
            FirmwareVersion = string.Empty;
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            EnsureOpen();
            var ret = ControlCanNative.VCI_ResetCAN(DeviceType, DeviceIndex, CanIndex);
            ThrowIfFailed(ret, "复位 CAN 失败");
            ret = ControlCanNative.VCI_StartCAN(DeviceType, DeviceIndex, CanIndex);
            ThrowIfFailed(ret, "重新启动 CAN 失败");
        }
    }

    public int Transmit(uint id, bool extended, bool remote, byte[] data, byte sendType)
    {
        lock (_sync)
        {
            EnsureOpen();
            if (WorkMode == 1)
                throw new InvalidOperationException("只听模式下不能发送。");

            var obj = new ControlCanNative.VCI_CAN_OBJ
            {
                ID = id,
                SendType = sendType,
                RemoteFlag = (byte)(remote ? 1 : 0),
                ExternFlag = (byte)(extended ? 1 : 0),
                DataLen = (byte)Math.Min(data.Length, 8)
            };

            unsafe
            {
                for (var i = 0; i < obj.DataLen; i++)
                    obj.Data[i] = data[i];
            }

            var ret = ControlCanNative.VCI_Transmit(DeviceType, DeviceIndex, CanIndex, [obj], 1);
            if (ret == ControlCanNative.StatusUsbLost)
            {
                HandleLost("USB-CAN 设备掉线。");
                return 0;
            }
            if (ret < 1)
                throw new InvalidOperationException("发送失败，请检查总线是否正常（多节点通信请使用“正常发送”）。");
            return ret;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Close();
        GC.SuppressFinalize(this);
    }

    private void ReceiveLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            int count;
            try
            {
                lock (_sync)
                {
                    if (!IsOpen)
                        break;
                    count = ControlCanNative.VCI_Receive(DeviceType, DeviceIndex, CanIndex, _rxBuffer, ReceiveCapacity, 0);
                }
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke("接收异常: " + ex.Message);
                break;
            }

            if (count == ControlCanNative.StatusUsbLost)
            {
                HandleLost("USB-CAN 设备掉线。");
                break;
            }

            if (count > 0)
            {
                var frames = new ReceivedCanFrame[count];
                for (var i = 0; i < count; i++)
                    frames[i] = ToFrame(_rxBuffer[i], CanIndex);
                FramesReceived?.Invoke(frames);
            }
            else
            {
                Thread.Sleep(1);
            }
        }
    }

    private static unsafe ReceivedCanFrame ToFrame(ControlCanNative.VCI_CAN_OBJ obj, uint channel)
    {
        var dlc = Math.Min(obj.DataLen, (byte)8);
        var data = new byte[dlc];
        for (var i = 0; i < dlc; i++)
            data[i] = obj.Data[i];

        return new ReceivedCanFrame
        {
            Channel = channel,
            Id = obj.ID,
            IsExtended = obj.ExternFlag != 0,
            IsRemote = obj.RemoteFlag != 0,
            Dlc = dlc,
            Data = data,
            DeviceTimeStamp = obj.TimeStamp,
            TimeFlag = obj.TimeFlag != 0
        };
    }

    private void HandleLost(string message)
    {
        Task.Run(Close);
        DeviceLost?.Invoke(message);
    }

    private void EnsureOpen()
    {
        EnsureNotDisposed();
        if (!IsOpen)
            throw new InvalidOperationException("设备未打开。");
    }

    private void EnsureNotDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(CanBusService));
    }

    private static void ThrowIfFailed(int ret, string action)
    {
        if (ret == ControlCanNative.StatusOk)
            return;
        if (ret == ControlCanNative.StatusUsbLost)
            throw new InvalidOperationException(action + "：USB-CAN 设备不存在或已掉线。");
        throw new InvalidOperationException(action + "。");
    }
}
