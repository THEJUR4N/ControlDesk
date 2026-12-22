using System;
using System.Runtime.InteropServices;

internal static class Native
{
	public struct Pad
	{
		public uint packet;

		public ushort buttons;

		public byte lt;

		public byte rt;

		public short lx;

		public short ly;

		public short rx;

		public short ry;
	}

	public struct Battery
	{
		public byte type;

		public byte level;
	}

	[DllImport("xinput1_4.dll")]
	public static extern uint XInputGetState(uint slot, out Pad pad);

	[DllImport("xinput1_4.dll")]
	public static extern uint XInputGetBatteryInformation(uint slot, byte device, out Battery result);

	[DllImport("kernel32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);

	[DllImport("user32.dll")]
	public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
