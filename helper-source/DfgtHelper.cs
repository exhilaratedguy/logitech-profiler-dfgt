// Driving Force GT helper.
//
// Logitech Gaming Software 5.10 uses kernel drivers from 2010 to do two things that games
// cannot do themselves: switch the wheel out of its 200-degree compatibility mode, and apply
// the "Degrees of Rotation" setting. Memory Integrity blocks those drivers. Both jobs are only
// 8-byte USB reports, so this program sends them from a normal, non-administrator process.
//
// The report bytes are the ones Logitech's own driver sends.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: AssemblyTitle("Driving Force GT helper")]
[assembly: AssemblyDescription("Native mode and rotation range for the Logitech Driving Force GT, without kernel drivers")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

static class DfgtHelper
{
    // OperatingRange is saved by the Profiler (Options > Global Device Settings). ActiveRange is what the
    // Profiler last applied, for example for a game with its own rotation; DfgtProfilerBridge.dll writes it.
    const string SettingsKey = @"Software\Logitech\Gaming Software\GlobalDeviceSettings\DrivingForceGT";
    const string SavedRange = "OperatingRange", ActiveRange = "ActiveRange";
    const int DefaultRange = 200;   // what the Profiler shows when nothing is saved yet
    const int MinRange = 40, MaxRange = 900;

    // Axis order for games, installed for all users by the MSI.
    const string AxisKey = @"SYSTEM\CurrentControlSet\Control\MediaProperties\PrivateProperties\Joystick\OEM\VID_046D&PID_C29A";

    const int MaxSwitchAttempts = 3;
    const int SwitchRetryMs = 4000;

    static readonly byte[] KeepModeOnReset = { 0x00, 0xF8, 0x0A, 0x00, 0x00, 0x00, 0x00, 0x00 };
    static readonly byte[] SwitchToNative  = { 0x00, 0xF8, 0x09, 0x03, 0x01, 0x00, 0x00, 0x00 };

    static readonly Dictionary<string, int> switchAttempts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    static string configuredPath;
    static int configuredRange;

    static int Main(string[] args)
    {
        using (var stop = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\DfgtHelper.Stop"))
        {
            bool isFirst;
            using (var instance = new Mutex(true, @"Local\DfgtHelper.Instance", out isFirst))
            {
                if (args.Length > 0 && args[0] == "--quit")
                {
                    if (isFirst) return 0;
                    stop.Set();
                    try { return instance.WaitOne(5000) ? 0 : 1; }
                    catch (AbandonedMutexException) { return 0; }
                }
                if (!isFirst) return 0;
                try { Run(stop); return 0; }
                catch (Exception e) { Log("stopped: " + e); return 1; }
            }
        }
    }

    static void Run(WaitHandle stop)
    {
        using (var devicesChanged = new AutoResetEvent(false))
        using (var settingsChanged = new AutoResetEvent(false))
        {
            var callback = new Native.NotifyCallback(delegate { devicesChanged.Set(); return 0; });
            IntPtr registration = Native.WatchHidDevices(callback);
            RegistryKey settings = null;
            Log("started");
            DropOutdatedAxisOrder();
            try
            {
                settings = WatchSettings(settings, settingsChanged);
                settings.DeleteValue(ActiveRange, false);          // left over from an earlier session
                var events = new[] { stop, devicesChanged, settingsChanged };
                while (true)
                {
                    bool retry = ServiceWheels(ReadRange(settings));
                    int signal = WaitHandle.WaitAny(events, retry ? SwitchRetryMs : Timeout.Infinite);
                    if (signal == 0) break;
                    if (signal == WaitHandle.WaitTimeout) continue;
                    if (stop.WaitOne(200)) break;      // let a burst of changes settle
                    if (signal == 2) settings = WatchSettings(settings, settingsChanged);
                }
            }
            finally
            {
                Native.CM_Unregister_Notification(registration);
                if (settings != null) settings.Dispose();
                GC.KeepAlive(callback);
            }
            Log("stopped");
        }
    }

    // DirectInput keeps a per-user copy of the axis order and never updates it. A copy left by an earlier Logitech
    // installation would swap the pedals, so remove one that differs; DirectInput then makes a new one.
    static void DropOutdatedAxisOrder()
    {
        try
        {
            string installed = AxisOrder(Registry.LocalMachine), used = AxisOrder(Registry.CurrentUser);
            if (installed == null || used == null || installed == used) return;
            Registry.CurrentUser.DeleteSubKeyTree(AxisKey, false);
            Log("removed an outdated axis order (" + used + ")");
        }
        catch (Exception e)
        {
            if (!(e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException)) throw;
            Log("could not check the axis order: " + e.Message);
        }
    }

    static string AxisOrder(RegistryKey hive)
    {
        using (RegistryKey axes = hive.OpenSubKey(AxisKey + @"\Axes"))
        {
            if (axes == null) return null;
            string order = "";
            foreach (string axis in new[] { "0", "1", "2" })
                using (RegistryKey key = axes.OpenSubKey(axis))
                {
                    var attributes = key == null ? null : key.GetValue("Attributes") as byte[];
                    order += " " + axis + ":" + (attributes == null ? "" : BitConverter.ToString(attributes));
                }
            return order.Trim();
        }
    }

    static RegistryKey WatchSettings(RegistryKey current, AutoResetEvent changed)
    {
        if (current == null || !Native.WatchKey(current, changed))
        {
            if (current != null) current.Dispose();
            current = Registry.CurrentUser.CreateSubKey(SettingsKey);
            Native.WatchKey(current, changed);
        }
        return current;
    }

    static int ReadRange(RegistryKey settings)
    {
        object value = null;
        try { value = settings.GetValue(ActiveRange) ?? settings.GetValue(SavedRange); }
        catch (IOException) { }                        // key was deleted; the watcher recreates it
        int range = value is int ? (int)value : DefaultRange;
        return Math.Max(MinRange, Math.Min(MaxRange, range));
    }

    // Returns true while a wheel is still waiting to leave compatibility mode.
    static bool ServiceWheels(int range)
    {
        bool retry = false;
        string nativePath = null;
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string path in Native.HidDevicePaths())
        {
            // The interface path carries the IDs, so other devices are never opened.
            if (path.IndexOf("vid_046d&pid_c29", StringComparison.OrdinalIgnoreCase) < 0) continue;
            present.Add(path);
            try
            {
                using (var wheel = Wheel.Open(path))
                {
                    if (wheel == null) continue;
                    if (wheel.IsNative)
                    {
                        nativePath = path;
                        if (path != configuredPath || range != configuredRange)
                        {
                            wheel.Send(0x00, 0xF8, 0x81, (byte)range, (byte)(range >> 8), 0x00, 0x00, 0x00);
                            configuredPath = path;
                            configuredRange = range;
                            Log("rotation set to " + range + " degrees");
                        }
                    }
                    else if (wheel.IsCompatDrivingForceGT)
                    {
                        int attempts;
                        switchAttempts.TryGetValue(path, out attempts);
                        if (attempts >= MaxSwitchAttempts) continue;
                        switchAttempts[path] = attempts + 1;
                        retry = true;
                        Thread.Sleep(100);
                        wheel.Send(KeepModeOnReset);
                        Log("switching to native mode, attempt " + (attempts + 1));
                        try { wheel.Send(SwitchToNative); }
                        catch (IOException) { }        // the wheel drops off the bus while switching
                    }
                }
            }
            catch (IOException e) { Log("wheel I/O failed: " + e.Message); }
        }

        if (nativePath == null) configuredPath = null;
        foreach (string gone in new List<string>(switchAttempts.Keys))
            if (!present.Contains(gone)) switchAttempts.Remove(gone);
        return retry;
    }

    static void Log(string message)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DfgtHelper");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "DfgtHelper.log");
            var info = new FileInfo(file);
            if (info.Exists && info.Length > 64 * 1024) info.Delete();
            File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff  ") + message + Environment.NewLine);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

sealed class Wheel : IDisposable
{
    readonly SafeFileHandle handle;
    readonly Native.HidAttributes id;
    readonly int reportLength;

    Wheel(SafeFileHandle handle, Native.HidAttributes id, int reportLength)
    {
        this.handle = handle; this.id = id; this.reportLength = reportLength;
    }

    public bool IsNative { get { return id.ProductID == 0xC29A; } }

    // Every Logitech wheel of that era shows up as C294 at first; the revision tells them apart.
    // Same test as Logitech's driver, so another wheel model is never sent this command.
    public bool IsCompatDrivingForceGT
    {
        get
        {
            return (id.ProductID == 0xC294 || id.ProductID == 0xC298)
                && (id.VersionNumber & 0xFF00) == 0x1300 && (id.VersionNumber & 0xFF) < 0x50;
        }
    }

    public static Wheel Open(string path)
    {
        var handle = Native.CreateFileW(path, Native.GenericReadWrite, Native.ShareReadWrite, IntPtr.Zero,
                                        Native.OpenExisting, Native.Overlapped, IntPtr.Zero);
        try
        {
            if (handle.IsInvalid) throw Native.LastError("open");
            var id = new Native.HidAttributes { Size = Marshal.SizeOf(typeof(Native.HidAttributes)) };
            if (!Native.HidD_GetAttributes(handle, ref id) || id.VendorID != 0x046D) return null;
            Native.HidCaps caps;
            if (!Native.TryGetCaps(handle, out caps) || caps.UsagePage != 1 || caps.OutputReportByteLength < 8) return null;
            var wheel = new Wheel(handle, id, caps.OutputReportByteLength);
            handle = null;
            return wheel;
        }
        finally { if (handle != null) handle.Dispose(); }
    }

    public void Send(params byte[] command)
    {
        var report = new byte[reportLength];
        Buffer.BlockCopy(command, 0, report, 0, command.Length);
        Native.Write(handle, report, 1000);
    }

    public void Dispose() { handle.Dispose(); }
}

static class Native
{
    public const uint GenericReadWrite = 0xC0000000, ShareReadWrite = 3, OpenExisting = 3, Overlapped = 0x40000000;
    static Guid hidInterface = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");

    [StructLayout(LayoutKind.Sequential)]
    public struct HidAttributes { public int Size; public ushort VendorID, ProductID, VersionNumber; }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct HidCaps { public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength; }

    [StructLayout(LayoutKind.Sequential, Size = 416)]
    struct NotifyFilter { public int Size, Flags, FilterType, Reserved; public Guid ClassGuid; }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate int NotifyCallback(IntPtr registration, IntPtr context, int action, IntPtr data, int dataSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern unsafe bool WriteFile(SafeFileHandle file, byte* buffer, int length, IntPtr written, NativeOverlapped* overlapped);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern unsafe bool GetOverlappedResult(SafeFileHandle file, NativeOverlapped* overlapped, out int transferred, bool wait);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern unsafe bool CancelIoEx(SafeFileHandle file, NativeOverlapped* overlapped);
    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_GetAttributes(SafeFileHandle device, ref HidAttributes attributes);
    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data);
    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")]
    static extern int HidP_GetCaps(IntPtr data, out HidCaps caps);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_SizeW(out int length, ref Guid interfaceClass, string deviceId, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_ListW(ref Guid interfaceClass, string deviceId, [Out] char[] buffer, int length, int flags);
    [DllImport("cfgmgr32.dll")]
    static extern int CM_Register_Notification(ref NotifyFilter filter, IntPtr context, NotifyCallback callback, out IntPtr registration);
    [DllImport("cfgmgr32.dll")]
    public static extern int CM_Unregister_Notification(IntPtr registration);
    [DllImport("advapi32.dll")]
    static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool subtree, uint filter, SafeWaitHandle changed, bool asynchronous);

    public static IOException LastError(string action)
    {
        int code = Marshal.GetLastWin32Error();
        return new IOException(action + ": " + new Win32Exception(code).Message + " (" + code + ")");
    }

    public static IntPtr WatchHidDevices(NotifyCallback callback)
    {
        var filter = new NotifyFilter { Size = Marshal.SizeOf(typeof(NotifyFilter)), ClassGuid = hidInterface };
        IntPtr registration;
        int error = CM_Register_Notification(ref filter, IntPtr.Zero, callback, out registration);
        if (error != 0) throw new InvalidOperationException("CM_Register_Notification failed: " + error);
        return registration;
    }

    public static string[] HidDevicePaths()
    {
        const int bufferTooSmall = 26;
        while (true)
        {
            int length;
            if (CM_Get_Device_Interface_List_SizeW(out length, ref hidInterface, null, 0) != 0) return new string[0];
            var buffer = new char[length];
            int error = CM_Get_Device_Interface_ListW(ref hidInterface, null, buffer, length, 0);
            if (error == bufferTooSmall) continue;
            return error != 0 ? new string[0] : new string(buffer).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }
    }

    public static bool TryGetCaps(SafeFileHandle device, out HidCaps caps)
    {
        const int success = 0x00110000;
        caps = new HidCaps();
        IntPtr data;
        if (!HidD_GetPreparsedData(device, out data)) return false;
        try { return HidP_GetCaps(data, out caps) == success; }
        finally { HidD_FreePreparsedData(data); }
    }

    public static bool WatchKey(RegistryKey key, AutoResetEvent changed)
    {
        const uint lastSet = 0x4, threadAgnostic = 0x10000000;
        return RegNotifyChangeKeyValue(key.Handle, false, lastSet | threadAgnostic, changed.SafeWaitHandle, true) == 0;
    }

    public static unsafe void Write(SafeFileHandle device, byte[] report, int timeoutMs)
    {
        const int ioPending = 997;
        using (var done = new ManualResetEvent(false))
        {
            var overlapped = new NativeOverlapped { EventHandle = done.SafeWaitHandle.DangerousGetHandle() };
            fixed (byte* buffer = report)
            {
                if (!WriteFile(device, buffer, report.Length, IntPtr.Zero, &overlapped) && Marshal.GetLastWin32Error() != ioPending)
                    throw LastError("write");
                if (!done.WaitOne(timeoutMs)) CancelIoEx(device, &overlapped);
                int sent;
                if (!GetOverlappedResult(device, &overlapped, out sent, true)) throw LastError("write");
            }
        }
    }
}
