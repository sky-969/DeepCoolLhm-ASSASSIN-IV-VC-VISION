using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using HidSharp;
using LibreHardwareMonitor.Hardware;

class Program
{
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQuery(string dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint dwFormat, out uint lpdwType, out PDH_FMT_COUNTERVALUE pValue);

    [StructLayout(LayoutKind.Explicit)]
    struct PDH_FMT_COUNTERVALUE
    {
        [FieldOffset(0)] public uint CStatus;
        [FieldOffset(8)] public double doubleValue;
    }

    const uint PDH_FMT_DOUBLE = 0x00000200;

    static void Main()
    {
        var computer = new Computer { IsCpuEnabled = true };
        computer.Open();

        PdhOpenQuery(null, IntPtr.Zero, out IntPtr query);
        PdhAddEnglishCounter(query, @"\Processor Information(_Total)\% Processor Utility", IntPtr.Zero, out IntPtr utilCounter);
        PdhCollectQueryData(query);

        byte[] basePacket = new byte[64];
        basePacket[0] = 16;
        basePacket[1] = 104;
        basePacket[2] = 1;
        basePacket[3] = 8;
        basePacket[4] = 12;
        basePacket[5] = 1;
        basePacket[6] = 2;

        HidStream stream = null;

        while (true)
        {
            Thread.Sleep(1000);

            try
            {
                // Если поток не открыт (первый запуск или выход из спящего режима) — подключаемся заново
                if (stream == null)
                {
                    var device = DeviceList.Local.GetHidDevices(0x3633)
                        .FirstOrDefault(d => d.ProductID == 31 || d.ProductID == 15);

                    if (device == null || !device.TryOpen(out stream))
                    {
                        continue; // Ждем следующую секунду, пока USB-контроллер инициализируется после сна
                    }
                }

                PdhCollectQueryData(query);
                PdhGetFormattedCounterValue(utilCounter, PDH_FMT_DOUBLE, out _, out var val);
                float load = (float)val.doubleValue;

                foreach (var hw in computer.Hardware)
                {
                    if (hw.HardwareType != HardwareType.Cpu) continue;
                    hw.Update();

                    float temp = hw.Sensors
                        .FirstOrDefault(s => s.SensorType == SensorType.Temperature &&
                            (s.Name.Contains("Tctl") || s.Name.Contains("Package")))?.Value ?? 0f;

                    float maxClock = hw.Sensors
                        .Where(s => s.SensorType == SensorType.Clock && s.Name.Contains("Core"))
                        .Select(s => s.Value ?? 0f)
                        .DefaultIfEmpty(0f)
                        .Max();

                    float power = hw.Sensors
                        .FirstOrDefault(s => s.SensorType == SensorType.Power &&
                            s.Name.Contains("Package"))?.Value ?? 0f;

                    if (load <= 0f)
                    {
                        load = hw.Sensors
                            .FirstOrDefault(s => s.SensorType == SensorType.Load &&
                                s.Name.Contains("Total"))?.Value ?? 0f;
                    }

                    byte[] packet = (byte[])basePacket.Clone();

                    ushort pwrVal = (ushort)Math.Round(power);
                    packet[7] = (byte)(pwrVal >> 8);
                    packet[8] = (byte)(pwrVal & 0xFF);

                    packet[9] = 0;
                    byte[] tempBytes = BitConverter.GetBytes((float)Math.Round(temp));
                    if (BitConverter.IsLittleEndian) Array.Reverse(tempBytes);
                    Array.Copy(tempBytes, 0, packet, 10, 4);

                    packet[14] = (byte)Math.Clamp((int)Math.Round(load), 0, 100);

                    ushort freqVal = (ushort)Math.Round(maxClock);
                    packet[15] = (byte)(freqVal >> 8);
                    packet[16] = (byte)(freqVal & 0xFF);

                    int sum = 0;
                    for (int i = 1; i <= 16; i++) sum += packet[i];
                    packet[17] = (byte)(sum % 256);
                    packet[18] = 22;

                    stream.Write(packet);
                }
            }
            catch
            {
                // При ошибке записи (например, ПК ушел в сон) сбрасываем поток для переподключения
                try { stream?.Dispose(); } catch { }
                stream = null;
            }
        }
    }
}
