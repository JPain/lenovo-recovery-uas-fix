// LenovoUasFix: makes Lenovo USB Recovery Creator list USB sticks that Windows reports as SCSI (UAS).
//
// The tool finds USB sticks with this WMI query (BurnUSBViewModel.GetUSBDriveList):
//   SELECT * FROM Win32_DiskDrive WHERE InterfaceType='USB' and (MediaType='Removable media other than floppy' or MediaType='Removable media')
// Sticks that use UAS (USB Attached SCSI) report InterfaceType 'SCSI', so the list stays empty.
//
// .NET runs StartupHook.Initialize() inside the tool before its own code starts (DOTNET_STARTUP_HOOKS).
// At that point the query text has not been read yet, so we rewrite it in the tool's in-memory
// metadata to also accept 'SCSI'. The removable-media test is kept, so internal drives (also 'SCSI',
// but 'Fixed hard disk media') are never offered. Nothing on disk is changed.
//
// Not covered: the separate check that runs when a stick is plugged in while the tool is open.
// Plug the stick in before starting the tool.

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;

internal class StartupHook
{
    const string OldQuery = "SELECT * FROM Win32_DiskDrive WHERE InterfaceType='USB' and (MediaType='Removable media other than floppy' or MediaType='Removable media')";
    // Same length as the old text (WQL ignores the trailing spaces), so it can be written over it in place.
    static readonly string NewQuery = "SELECT * FROM Win32_DiskDrive WHERE (InterfaceType='USB' or InterfaceType='SCSI') and MediaType LIKE 'Removable media%'".PadRight(OldQuery.Length);

    static readonly string LogFile = Path.Combine(Path.GetTempPath(), "LenovoUasFix.log");

    public static void Initialize()
    {
        try
        {
            var app = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "USBRecoveryCreator");
            if (app == null) { Log("USBRecoveryCreator is not the app being started; doing nothing."); return; }
            Log($"USBRecoveryCreator {app.GetName().Version}, .NET {Environment.Version}, {IntPtr.Size * 8}-bit");
            Patch(app);
        }
        catch (Exception e)
        {
            Log("Could not apply the fix; the tool runs unchanged. " + e);
        }
    }

    static unsafe void Patch(Assembly app)
    {
        if (!app.TryGetRawMetadata(out byte* metadata, out int length))
            throw new InvalidOperationException("Could not read the tool's metadata.");

        // String literals live in the "#US" heap, stored as UTF-16 with a length prefix.
        var (heapStart, heapSize) = FindStream(metadata, "#US");
        var heap = new Span<byte>(metadata + heapStart, heapSize);
        var oldBytes = Encoding.Unicode.GetBytes(OldQuery);
        int at = heap.IndexOf(oldBytes);
        if (at < 0) { Log("Drive query not found. This version of the tool is not supported; it runs unchanged."); return; }
        if (heap.Slice(at + 1).IndexOf(oldBytes) >= 0) { Log("Drive query found more than once; not patching."); return; }

        byte* target = metadata + heapStart + at;
        var size = (UIntPtr)oldBytes.Length;
        if (!VirtualProtect(target, size, PAGE_READWRITE, out uint oldProtect))
            throw new InvalidOperationException("VirtualProtect failed: " + Marshal.GetLastWin32Error());
        Encoding.Unicode.GetBytes(NewQuery).CopyTo(new Span<byte>(target, oldBytes.Length));
        VirtualProtect(target, size, oldProtect, out _);

        // Read the literal back the way the tool will: through the runtime, by its token.
        int prefix = oldBytes.Length + 1 > 0x7F ? 2 : 1;
        int token = 0x70000000 | (at - prefix);
        string seen = app.ManifestModule.ResolveString(token);
        Log(seen == NewQuery ? "Drive query patched: USB sticks reported as SCSI (UAS) will be listed."
                             : "Patched the bytes, but the runtime still reads: " + seen);
    }

    // Finds a metadata stream by name (ECMA-335 II.24.2.1-2).
    static unsafe (int offset, int size) FindStream(byte* md, string name)
    {
        if (*(uint*)md != 0x424A5342) throw new InvalidOperationException("Bad metadata signature.");
        int versionLength = *(int*)(md + 12);
        byte* p = md + 16 + versionLength + 2;          // skip Flags
        int streams = *(ushort*)p; p += 2;
        for (int i = 0; i < streams; i++)
        {
            int offset = *(int*)p, size = *(int*)(p + 4);
            p += 8;
            string streamName = Marshal.PtrToStringAnsi((IntPtr)p);
            p += (streamName.Length + 4) & ~3;            // name is null-terminated, padded to 4 bytes
            if (streamName == name) return (offset, size);
        }
        throw new InvalidOperationException(name + " stream not found.");
    }

    static void Log(string message)
    {
        try { File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}"); }
        catch { }
    }

    const uint PAGE_READWRITE = 0x04;

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern unsafe bool VirtualProtect(void* address, UIntPtr size, uint newProtect, out uint oldProtect);
}
