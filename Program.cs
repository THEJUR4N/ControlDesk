using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Program
{
	// Exercise the production polling loop with synthetic XInput responses.
	private static bool CheckMonitorRecovery(int slowReads, string expected)
	{
		int reads = 0;
		using (var monitor = new Monitor(0, "prueba aislada", false,
			delegate(uint slot, out Native.Pad pad)
			{
				if (++reads <= slowReads) System.Threading.Thread.Sleep(50);
				pad = new Native.Pad();
				return 0;
			}))
		{
			monitor.Start();
			bool slow = false, adjusted = false;
			var watch = Stopwatch.StartNew();
			while (watch.ElapsedMilliseconds < 2800)
			{
				Item item;
				while (monitor.Events.TryDequeue(out item))
				{
					if (item.Type == "API LENTA") slow = true;
					if (item.Type == "AJUSTE AUTOMÁTICO") adjusted = true;
					if (item.Type == "CONTROL CALIBRADO" || item.Type == "SONDEO RESTABLECIDO")
						return slow && item.Type == expected && adjusted == (slowReads > 1) && !monitor.Recalibrating;
				}
				System.Threading.Thread.Sleep(15);
			}
			return false;
		}
	}

	[STAThread]
	public static int Main(string[] args)
	{
		if(args.Length==1 && args[0]=="--text-ui-test")return TextColorQa.Run();
        if(args.Length==1 && args[0]=="--table-frame-test")return TableFrameQa.Run();
		if (args.Length == 2 && args[0] == "--benchmark-clock")
		{
			PollQa.Benchmark(args[1]);
			return 0;
		}
		if (args.Length > 0 && args[0] == "--self-test")
		{
			Movement movement = new Movement();
			if (movement.Check(10.0, changed: true, test: false, healthy: true) != 0.0 || movement.Check(20.0, changed: true, test: true, healthy: true) != 0.0 || movement.Check(30.0, changed: true, test: true, healthy: true) != 0.0 || movement.Check(140.0, changed: true, test: true, healthy: true) != 110.0)
			{
				return 1;
			}
			if (movement.Check(150.0, changed: true, test: true, healthy: true) != 0.0 || movement.Check(280.0, changed: true, test: true, healthy: false) != 0.0 || movement.Check(350.0, changed: true, test: true, healthy: true) != 0.0)
			{
				return 2;
			}
			if (Marshal.SizeOf(typeof(Native.Pad)) != 16 || Marshal.SizeOf(typeof(Native.Battery)) != 2)
			{
				return 3;
			}
			if (!ConnectionEvidence.SelfTest() || !BleReadout.SelfTest()) return 42;
			int recoveryCheck = PollQa.Validate();
			if (recoveryCheck != 0) return recoveryCheck;
			if (!CheckMonitorRecovery(1,"SONDEO RESTABLECIDO") || !CheckMonitorRecovery(2,"CONTROL CALIBRADO")) return 19;
			long now = 1000L * Stopwatch.Frequency;
			using (ListView rows = new ListView())
			{
				rows.Items.Add(new ListViewItem("expired reordered") { Tag = now - 301L * Stopwatch.Frequency });
				rows.Items.Add(new ListViewItem("on boundary") { Tag = now - 300L * Stopwatch.Frequency });
				rows.Items.Add(new ListViewItem("fresh") { Tag = now - 120L * Stopwatch.Frequency });
				MainForm.TrimRows(rows, now);
				if (rows.Items.Count != 2 || rows.Items[0].Text != "on boundary" || rows.Items[1].Text != "fresh") return 12;
				MainForm.TrimRows(rows, now + 400L * Stopwatch.Frequency);
				if (rows.Items.Count != 0) return 13;
			}
			var drift = new StickStudy();
			for (int j=0;j<100;j++) drift.Center(new Native.Pad {lx=1100,ly=-600,rx=800,ry=100});
			for (int j=0;j<48;j++) drift.Range(new Native.Pad {lx=(short)(j%2==0?32767:-32768),ly=(short)(j%2==0?-32768:32767),
				rx=(short)(j%2==0?-32768:32767),ry=(short)(j%2==0?32767:-32768)});
			if (!drift.HasCenter || !drift.HasRange || Math.Abs(drift.Preview(0,1100,-600).X)>.001 ||
				drift.Suggested<.04 || drift.Suggested>.07) return 15;
			if (!TrialResult.Compare(new TrialResult(100,12,0,2,0,0,1900,280),
				new TrialResult(100,0,0,0,0,0,190,3)).Contains("USB fue más estable")) return 16;
			if (!TrialResult.Compare(new TrialResult(100,12,98,2,1,0,1900,280),
				new TrialResult(100,0,0,0,0,0,190,3)).Contains("no hay una comparación válida")) return 17;
			if (!TrialResult.Compare(new TrialResult(100,12,0,2,0,7,1900,280),
				new TrialResult(100,0,0,0,0,0,190,3)).Contains("pausas del monitor")) return 18;
			Native.Pad pad;
			uint rc = Native.XInputGetState(0u, out pad);
			if (rc != 0 && rc != 1167) return 14;
			return 0;
		}
		if(args.Length==2 && args[0]=="--keyboard-probe") return KeyboardCheck.Probe(args[1])?0:43;
		if(args.Length==2 && args[0]=="--ble-probe")
		{
			System.IO.File.WriteAllText(args[1],BleReadout.Probe(),System.Text.Encoding.UTF8);
			return 0;
		}
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(defaultValue: false);
		int slot;
		if (args.Length == 3 && args[0] == "--resume" && int.TryParse(args[1], out slot))
			Application.Run(new MainForm(false, slot, args[2]));
		else
			Application.Run(new MainForm(args.Length > 0 && (args[0] == "--smoke-ui" || args[0] == "--smoke-calibration" || args[0] == "--smoke-connection"),
				-1,null,args.Length > 0 && args[0] == "--smoke-calibration",args.Length > 0 && args[0] == "--smoke-connection"));
		return 0;
	}
}
