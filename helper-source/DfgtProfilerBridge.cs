// Profiler bridge for the Driving Force GT.
//
// Logitech Profiler 5.10 talks to its kernel driver through one COM class in W2kDAPI.dll.
// Without that driver, W2kDAPI cannot tell the Profiler which wheel model is attached, so the
// Profiler lists no device. This class takes W2kDAPI's place: it hands every call to the original,
// unmodified DLL and only supplies what the driver used to:
//   - the model number of the wheel
//   - rotation changes, which it passes on to DfgtHelper.exe through the registry
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

[assembly: AssemblyTitle("Driving Force GT bridge for Logitech Profiler")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: ComVisible(false)]

[ComVisible(true), Guid("60150901-C4AE-11D1-B59B-00A0C9971EFC"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDriverAccess
{
    // Only the two methods below are interpreted. The rest are forwarded with their raw arguments;
    // eight covers the longest one, and unused ones are never looked at.
    [PreserveSig] int Slot3(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot4(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot5(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot6(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot7(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot8(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot9(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot10(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot11(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot12(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot13(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot14(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot15(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot16(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot17(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot18(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot19(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot20(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot21(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot22(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot23(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot24(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot25(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot26(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot27(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot28(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot29(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot30(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot31(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
    [PreserveSig] int Slot32(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);
}

[ComVisible(true), Guid("60150900-C4AE-11D1-B59B-00A0C9971EFC"), ClassInterface(ClassInterfaceType.None)]
public sealed class DriverAccess : IDriverAccess
{
    const int Ok = 0;
    const string WheelId = "VID_046D&PID_C29A";
    const int WheelModel = 0x3A;            // W2kDAPI's own number for "DrivingForceGT"
    const int SetProperty = 0x8013;         // W2kDAPI's own command number
    const int OperatingRange = 0x15;        // W2kDAPI's own number for "OperatingRange"
    const string SettingsKey = @"Software\Logitech\Gaming Software\GlobalDeviceSettings\DrivingForceGT";

    readonly IntPtr original = CreateOriginal();

    ~DriverAccess() { Marshal.Release(original); }

    // GetModel(const char* deviceId, int* model)
    public int Slot6(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8)
    {
        int result = Forward(6, a1, a2, a3, a4, a5, a6, a7, a8);
        if (result != Ok && a1 != IntPtr.Zero && a2 != IntPtr.Zero
            && Marshal.PtrToStringAnsi(a1).StartsWith(WheelId, StringComparison.OrdinalIgnoreCase))
        {
            Marshal.WriteInt32(a2, WheelModel);
            result = Ok;
        }
        Trace(6, a1, a2, result);
        return result;
    }

    // SendToDriver(int command, void* input, ...). "Set property" takes { int model; int property; int value; },
    // where the top bit of value is an on/off flag.
    public int Slot24(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8)
    {
        if ((int)a1.ToInt64() == SetProperty && a2 != IntPtr.Zero
            && Marshal.ReadInt32(a2) == WheelModel && Marshal.ReadInt32(a2, 4) == OperatingRange)
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKey))
                key.SetValue("ActiveRange", Marshal.ReadInt32(a2, 8) & 0x7FFFFFFF, RegistryValueKind.DWord);
        return Forward(24, a1, a2, a3, a4, a5, a6, a7, a8);
    }

    public int Slot3(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(3, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot4(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(4, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot5(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(5, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot7(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(7, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot8(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(8, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot9(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(9, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot10(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(10, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot11(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(11, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot12(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(12, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot13(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(13, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot14(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(14, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot15(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(15, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot16(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(16, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot17(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(17, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot18(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(18, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot19(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(19, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot20(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(20, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot21(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(21, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot22(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(22, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot23(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(23, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot25(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(25, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot26(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(26, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot27(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(27, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot28(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(28, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot29(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(29, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot30(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(30, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot31(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(31, a1, a2, a3, a4, a5, a6, a7, a8); }
    public int Slot32(IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8) { return Forward(32, a1, a2, a3, a4, a5, a6, a7, a8); }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int Method(IntPtr self, IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8);

    int Forward(int slot, IntPtr a1, IntPtr a2, IntPtr a3, IntPtr a4, IntPtr a5, IntPtr a6, IntPtr a7, IntPtr a8)
    {
        IntPtr address = Marshal.ReadIntPtr(Marshal.ReadIntPtr(original), slot * IntPtr.Size);
        var method = (Method)Marshal.GetDelegateForFunctionPointer(address, typeof(Method));
        int result = method(original, a1, a2, a3, a4, a5, a6, a7, a8);
        if (slot != 6) Trace(slot, a1, a2, result);
        return result;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryExW(string name, IntPtr reserved, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    static extern IntPtr GetProcAddress(IntPtr module, string name);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int GetClassObject(ref Guid classId, ref Guid interfaceId, out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateInstance(IntPtr self, IntPtr outer, ref Guid interfaceId, out IntPtr instance);

    static IntPtr CreateOriginal()
    {
        const uint alteredSearchPath = 8;
        string path = Path.Combine(Path.GetDirectoryName(new Uri(Assembly.GetExecutingAssembly().CodeBase).LocalPath), "W2kDAPI.dll");
        IntPtr module = LoadLibraryExW(path, IntPtr.Zero, alteredSearchPath);
        if (module == IntPtr.Zero) Marshal.ThrowExceptionForHR(Marshal.GetHRForLastWin32Error());

        Guid classId = typeof(DriverAccess).GUID, interfaceId = typeof(IDriverAccess).GUID;
        Guid factoryId = new Guid("00000001-0000-0000-C000-000000000046");
        IntPtr factory, instance;
        var getClassObject = (GetClassObject)Marshal.GetDelegateForFunctionPointer(GetProcAddress(module, "DllGetClassObject"), typeof(GetClassObject));
        Marshal.ThrowExceptionForHR(getClassObject(ref classId, ref factoryId, out factory));
        try
        {
            IntPtr address = Marshal.ReadIntPtr(Marshal.ReadIntPtr(factory), 3 * IntPtr.Size);
            var createInstance = (CreateInstance)Marshal.GetDelegateForFunctionPointer(address, typeof(CreateInstance));
            Marshal.ThrowExceptionForHR(createInstance(factory, IntPtr.Zero, ref interfaceId, out instance));
        }
        finally { Marshal.Release(factory); }
        return instance;
    }

    [System.Diagnostics.Conditional("TRACE_CALLS")]
    static void Trace(int slot, IntPtr a1, IntPtr a2, int result)
    {
        string detail = "";
        if (slot == 6) detail = " \"" + Marshal.PtrToStringAnsi(a1) + "\" -> model 0x" + Marshal.ReadInt32(a2).ToString("X");
        if (slot == 24) { detail = " code 0x" + ((int)a1.ToInt64()).ToString("X"); if ((int)a1.ToInt64() == 0x8013) detail += " model 0x" + Marshal.ReadInt32(a2).ToString("X") + " property 0x" + Marshal.ReadInt32(a2, 4).ToString("X") + " value 0x" + Marshal.ReadInt32(a2, 8).ToString("X") + " (" + (Marshal.ReadInt32(a2, 8) & 0x7FFFFFFF) + ")"; }
        File.AppendAllText(Path.Combine(Path.GetTempPath(), "DfgtBridge.trace.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " slot " + slot + detail + " = 0x" + result.ToString("X8") + Environment.NewLine);
    }
}
