using System.Runtime.InteropServices;

// Load cldapi.dll, shell32.dll and kernel32.dll only from System32, never from the folder the
// portable exe was unzipped into (for example Downloads), to rule out DLL planting.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
