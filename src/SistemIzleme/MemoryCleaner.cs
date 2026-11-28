using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SistemIzleme;

/// <summary>
/// RAM status (in use / standby / free) and purging the standby list, like ISLC/RAMMap "Empty Standby List".
/// Only cached, unused pages are dropped; working sets of running programs are left alone on purpose
/// (emptying those just makes games page their data back in and stutter).
/// </summary>
public static class MemoryCleaner
{
	public readonly record struct Status(ulong Total, ulong Available, ulong? Standby, ulong? Free)
	{
		public ulong Used => Total - Available;
	}

	private const int SystemMemoryListInformation = 80;

	private const int MemoryPurgeStandbyList = 4;

	private static bool _privilege;

	public static Status Get()
	{
		MemoryStatusEx ms = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
		GlobalMemoryStatusEx(ref ms);
		ulong? standby = null, free = null;
		EnsurePrivilege();
		// SYSTEM_MEMORY_LIST_INFORMATION: Zero, Free, Modified, ModifiedNoWrite, Bad, Standby[8], Repurposed[8], ModifiedPageFile
		const int count = 22;
		IntPtr buf = Marshal.AllocHGlobal(IntPtr.Size * count);
		try
		{
			if (NtQuerySystemInformation(SystemMemoryListInformation, buf, IntPtr.Size * count, out _) == 0)
			{
				ulong page = (ulong)Environment.SystemPageSize;
				ulong Read(int i) => (ulong)Marshal.ReadIntPtr(buf, i * IntPtr.Size).ToInt64();
				free = (Read(0) + Read(1)) * page;
				ulong s = 0;
				for (int i = 5; i < 13; i++)
				{
					s += Read(i);
				}
				standby = s * page;
			}
		}
		finally
		{
			Marshal.FreeHGlobal(buf);
		}
		return new Status(ms.TotalPhys, ms.AvailPhys, standby, free);
	}

	/// <summary>Drops the standby list; true on success. Needs admin (the app always runs elevated).</summary>
	public static bool PurgeStandby()
	{
		EnsurePrivilege();
		int command = MemoryPurgeStandbyList;
		return NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int)) == 0;
	}

	/// <summary>ISLC-style rule: little truly free memory while a large standby list could be released.</summary>
	public static bool ShouldAutoPurge(Status s)
	{
		const ulong gb = 1UL << 30;
		return s.Standby >= gb && s.Free < Math.Max(gb, s.Total / 10);
	}

	private static void EnsurePrivilege()
	{
		if (_privilege)
		{
			return;
		}
		// SeProfileSingleProcessPrivilege is held by admins but disabled by default; both calls need it enabled
		if (!OpenProcessToken(GetCurrentProcess(), 0x20 | 0x8, out IntPtr token)) // ADJUST_PRIVILEGES | QUERY
		{
			return;
		}
		try
		{
			TokenPrivileges tp = new TokenPrivileges { Count = 1, Attributes = 2 }; // SE_PRIVILEGE_ENABLED
			if (LookupPrivilegeValue(null, "SeProfileSingleProcessPrivilege", out tp.Luid) && AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero))
			{
				_privilege = Marshal.GetLastWin32Error() == 0; // ERROR_NOT_ALL_ASSIGNED when not admin
			}
		}
		finally
		{
			CloseHandle(token);
		}
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MemoryStatusEx
	{
		public uint Length;
		public uint MemoryLoad;
		public ulong TotalPhys;
		public ulong AvailPhys;
		public ulong TotalPageFile;
		public ulong AvailPageFile;
		public ulong TotalVirtual;
		public ulong AvailVirtual;
		public ulong AvailExtendedVirtual;
	}

	[StructLayout(LayoutKind.Sequential, Pack = 4)]
	private struct TokenPrivileges
	{
		public uint Count;
		public long Luid;
		public uint Attributes;
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

	[DllImport("ntdll.dll")]
	private static extern int NtQuerySystemInformation(int infoClass, IntPtr info, int length, out int returnLength);

	[DllImport("ntdll.dll")]
	private static extern int NtSetSystemInformation(int infoClass, ref int info, int length);

	[DllImport("kernel32.dll")]
	private static extern IntPtr GetCurrentProcess();

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

	[DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
	private static extern bool LookupPrivilegeValue(string? system, string name, out long luid);

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokenPrivileges state, uint length, IntPtr previous, IntPtr returnLength);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(IntPtr handle);
}
