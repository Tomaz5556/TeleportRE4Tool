using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Tptre4.Services
{
    public static class MemoryService
    {
        public const long StageNumberAddress = 0x03404B5C;

        public static readonly (string Name, int Offset, int Length, byte Fill)[] AevFields =
        [
            ("One",   -91,  2, 0x01),
            ("FF4",   -88,  4, 0xFF),
            ("FF32",  -76, 32, 0xFF),
            ("One2",  -43,  2, 0x01),
            ("One3",  -40,  2, 0x01),
            ("Zeros",  19, 14, 0x00)
        ];

        private const int MEM_PRIVATE = 0x20000;
        public const uint ProcessVmRead = 0x0010;
        public const uint ProcessVmWrite = 0x0020;
        public const uint ProcessVmOperation = 0x0008;
        public const uint ProcessQueryInformation = 0x0400;
        public const uint ProcessAllAccess = 0x0010 | 0x0020 | 0x0008 | 0x0400;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out int lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out int lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern int VirtualQueryEx(IntPtr hProcess, IntPtr lpAddress, out MEMORY_BASIC_INFORMATION lpBuffer, int dwLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORY_BASIC_INFORMATION
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public IntPtr RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
        }

        public static IntPtr Open(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId) =>
            OpenProcess(dwDesiredAccess, bInheritHandle, dwProcessId);

        public static bool Read(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out int lpNumberOfBytesRead) =>
            ReadProcessMemory(hProcess, lpBaseAddress, lpBuffer, nSize, out lpNumberOfBytesRead);

        public static bool Write(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out int lpNumberOfBytesWritten) =>
            WriteProcessMemory(hProcess, lpBaseAddress, lpBuffer, nSize, out lpNumberOfBytesWritten);

        public static bool Close(IntPtr hObject) => CloseHandle(hObject);

        public static bool TryGetGameProcessId(string processName, out int pid)
        {
            pid = 0;
            if (string.IsNullOrWhiteSpace(processName))
            {
                return false;
            }
            
            Process[] processes = Process.GetProcessesByName(processName);
            if (processes.Length == 0)
            {
                return false;
            }
            pid = processes[0].Id;
            return true;
        }

        public static bool IsReadableProtect(uint protect) =>
            protect == 0x02 || protect == 0x04 || protect == 0x20 || protect == 0x40 || protect == 0x80;

        public static List<Tuple<long, long>> CollectRegions(IntPtr hProc, int mode)
        {
            var regions = new List<Tuple<long, long>>();
            long current = 0;
            int mbiSize = Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();

            while (true)
            {
                int r = VirtualQueryEx(hProc, new IntPtr(current), out MEMORY_BASIC_INFORMATION mbi, mbiSize);
                if (r == 0)
                {
                    break;
                }

                long baseAddr = mbi.BaseAddress.ToInt64();
                long regionSize = mbi.RegionSize.ToInt64();

                if (mbi.State == 0x1000 && regionSize > 0 && IsReadableProtect(mbi.Protect))
                {
                    bool isPrivate = mbi.Type == MEM_PRIVATE;
                    bool include = (mode == 0) || (mode == 1 && isPrivate) || (mode == 2 && !isPrivate);
                    if (include)
                    {
                        regions.Add(Tuple.Create(baseAddr, regionSize));
                    }
                }
                
                long next = baseAddr + regionSize;
                if (next <= current)
                {
                    break;
                }
                current = next;
                if (current < 0)
                {
                    break;
                }
            }
            return regions;
        }

        public static IntPtr SearchPatternDirect(IntPtr hProc, byte[] pattern)
        {
            for (int tentativa = 1; tentativa <= 3; tentativa++)
            {
                IntPtr found = ScanPatternInRegions(hProc, pattern, CollectRegions(hProc, 1));
                if (found != IntPtr.Zero)
                {
                    return found;
                }

                found = ScanPatternInRegions(hProc, pattern, CollectRegions(hProc, 2));
                if (found != IntPtr.Zero)
                {
                    return found;
                }

                if (tentativa < 3)
                {
                    Thread.Sleep(100);
                }
            }
            return IntPtr.Zero;
        }

        public static IntPtr ScanPatternInRegions(IntPtr hProc, byte[] pattern, List<Tuple<long, long>> regions)
        {
            int patternLen = pattern.Length;

            foreach (var reg in regions)
            {
                long baseAddr = reg.Item1;
                long regionSize = reg.Item2;
                long offset = 0;

                while (offset < regionSize)
                {
                    int overlap = patternLen - 1;
                    int chunkSize = (int)Math.Min(4 * 1024 * 1024 - overlap, regionSize - offset);
                    if (chunkSize <= 0)
                    {
                        chunkSize = 1;
                    }

                    byte[] buf = new byte[chunkSize + overlap];
                    if (!(Read(hProc, new IntPtr(baseAddr + offset), buf, buf.Length, out int read) && read > 0))
                    {
                        offset += chunkSize;
                        continue;
                    }

                    int searchLimit = read - patternLen;
                    if (searchLimit < 0)
                    {
                        searchLimit = 0;
                    }

                    for (int i = 0; i <= searchLimit; i++)
                    {
                        bool match = true;
                        for (int j = 0; j < patternLen; j++)
                        {
                            if (buf[i + j] != pattern[j])
                            {
                                match = false;
                                break;
                            }
                        }
                        if (match)
                        {
                            return new IntPtr(baseAddr + offset + i);
                        }
                    }
                    offset += chunkSize;
                }
            }
            return IntPtr.Zero;
        }
    }
}
