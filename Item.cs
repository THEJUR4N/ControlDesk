using System;
using System.Diagnostics;

internal sealed class Item
{
	public readonly DateTime Time;
	public readonly long Stamp;

	public readonly string Type;

	public readonly string Detail;

	public Item(string type, string detail)
	{
		Time = DateTime.Now;
		Stamp = Stopwatch.GetTimestamp();
		Type = type;
		Detail = detail;
	}
}
