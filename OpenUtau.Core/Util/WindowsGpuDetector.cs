using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OpenUtau.Core.Util {
    internal static partial class WindowsGpuDetector {
        public static unsafe bool IsIndirectDisplayAdapter(IReadOnlyDictionary<string, string> metadata) {
            if (!OS.IsWindows() ||
                !metadata.TryGetValue("LUID", out var luidText) ||
                !ulong.TryParse(luidText, out var luid)) {
                return false;
            }

            var adapter = new OpenAdapterFromLuid {
                adapterIdLow = (uint)luid,
                adapterIdHigh = (int)(luid >> 32),
            };
            if (D3DKMTOpenAdapterFromLuid(ref adapter) < 0) {
                return false;
            }
            try {
                uint adapterType = 0;
                var query = new QueryAdapterInfo {
                    adapterHandle = adapter.adapterHandle,
                    type = 15,
                    data = &adapterType,
                    size = sizeof(uint),
                };
                return D3DKMTQueryAdapterInfo(ref query) >= 0 && IsIndirectDisplayAdapter(adapterType);
            } finally {
                D3DKMTCloseAdapter(ref adapter.adapterHandle);
            }
        }

        internal static bool IsIndirectDisplayAdapter(uint adapterType) {
            const uint indirectDisplayDevice = 1u << 6;
            return (adapterType & indirectDisplayDevice) != 0;
        }

        /// <summary>
        /// Enumerates physical hardware DXGI adapters on Windows using dxgi.dll.
        /// Returned deviceId indices match AppendExecutionProvider_DML(deviceId) 1-to-1.
        /// </summary>
        public static unsafe List<(int deviceId, string description)> EnumerateHardwareAdapters() {
            var result = new List<(int deviceId, string description)>();
            if (!OperatingSystem.IsWindows()) {
                return result;
            }

            const int DXGI_ERROR_NOT_FOUND = unchecked((int)0x887A0002);
            const uint DXGI_ADAPTER_FLAG_SOFTWARE = 2;
            const uint MICROSOFT_VENDOR_ID = 0x1414;

            Guid factoryGuid = typeof(IDXGIFactory1).GUID;
            IntPtr factoryPtr = IntPtr.Zero;
            try {
                int hr = CreateDXGIFactory1(ref factoryGuid, out factoryPtr);
                if (hr < 0 || factoryPtr == IntPtr.Zero) {
                    return result;
                }

                var factory = (IDXGIFactory1)Marshal.GetObjectForIUnknown(factoryPtr);
                try {
                    for (uint i = 0; i < 32; ++i) {
                        int enumHr = factory.EnumAdapters1(i, out IntPtr adapterPtr);
                        if (enumHr == DXGI_ERROR_NOT_FOUND || enumHr < 0 || adapterPtr == IntPtr.Zero) {
                            break;
                        }
                        try {
                            var adapter = (IDXGIAdapter1)Marshal.GetObjectForIUnknown(adapterPtr);
                            try {
                                if (adapter.GetDesc1(out DXGI_ADAPTER_DESC1 desc) >= 0) {
                                    bool isSoftware = (desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) != 0
                                        || (desc.VendorId == MICROSOFT_VENDOR_ID && desc.DedicatedVideoMemory == 0);
                                    if (!isSoftware) {
                                        string name = new string(desc.Description).TrimEnd('\0').Trim();
                                        if (string.IsNullOrEmpty(name)) {
                                            name = $"DirectML GPU #{i}";
                                        }
                                        result.Add(((int)i, name));
                                    }
                                }
                            } finally {
                                Marshal.ReleaseComObject(adapter);
                            }
                        } finally {
                            Marshal.Release(adapterPtr);
                        }
                    }
                } finally {
                    Marshal.ReleaseComObject(factory);
                }
            } catch {
                // Fallback safely if DXGI is unavailable (e.g. headless VM).
            } finally {
                if (factoryPtr != IntPtr.Zero) {
                    Marshal.Release(factoryPtr);
                }
            }
            return result;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private unsafe struct DXGI_ADAPTER_DESC1 {
            public fixed char Description[128];
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public nuint DedicatedVideoMemory;
            public nuint DedicatedSystemMemory;
            public nuint SharedSystemMemory;
            public long AdapterLuid;
            public uint Flags;
        }

        [ComImport]
        [Guid("770aae78-f26f-4dba-a829-253c83d1b387")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIFactory1 {
            // IDXGIObject
            int SetPrivateData(ref Guid name, uint dataSize, IntPtr data);
            int SetPrivateDataInterface(ref Guid name, IntPtr unknown);
            int GetPrivateData(ref Guid name, ref uint dataSize, IntPtr data);
            int GetParent(ref Guid riid, out IntPtr parent);
            // IDXGIFactory
            int EnumAdapters(uint adapter, out IntPtr adapterPtr);
            int MakeWindowAssociation(IntPtr windowHandle, uint flags);
            int GetWindowAssociation(out IntPtr windowHandle);
            int CreateSwapChain(IntPtr device, IntPtr desc, out IntPtr swapChain);
            int CreateSoftwareAdapter(IntPtr module, out IntPtr adapterPtr);
            // IDXGIFactory1
            [PreserveSig]
            int EnumAdapters1(uint adapter, out IntPtr adapterPtr);
            [PreserveSig]
            int IsCurrent();
        }

        [ComImport]
        [Guid("29038f61-3839-4626-91fd-086879011a05")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIAdapter1 {
            // IDXGIObject
            int SetPrivateData(ref Guid name, uint dataSize, IntPtr data);
            int SetPrivateDataInterface(ref Guid name, IntPtr unknown);
            int GetPrivateData(ref Guid name, ref uint dataSize, IntPtr data);
            int GetParent(ref Guid riid, out IntPtr parent);
            // IDXGIAdapter
            int EnumOutputs(uint output, out IntPtr outputPtr);
            int GetDesc(IntPtr desc);
            int CheckInterfaceSupport(ref Guid interfaceName, out long umdVersion);
            // IDXGIAdapter1
            [PreserveSig]
            int GetDesc1(out DXGI_ADAPTER_DESC1 desc);
        }

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

        [StructLayout(LayoutKind.Sequential)]
        private struct OpenAdapterFromLuid {
            public uint adapterIdLow;
            public int adapterIdHigh;
            public uint adapterHandle;
        }

        [StructLayout(LayoutKind.Sequential)]
        private unsafe struct QueryAdapterInfo {
            public uint adapterHandle;
            public uint type;
            public void* data;
            public uint size;
        }

        [LibraryImport("gdi32.dll")]
        private static partial int D3DKMTOpenAdapterFromLuid(ref OpenAdapterFromLuid request);

        [LibraryImport("gdi32.dll")]
        private static partial int D3DKMTQueryAdapterInfo(ref QueryAdapterInfo request);

        [LibraryImport("gdi32.dll")]
        private static partial int D3DKMTCloseAdapter(ref uint adapterHandle);
    }
}
