using System.Runtime.InteropServices;

// A program that runs from any folder must not load a DLL that somebody put next to it.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
