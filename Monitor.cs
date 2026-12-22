using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

internal sealed class Monitor : IDisposable
{
	private readonly ManualResetEvent stop = new ManualResetEvent(initialState: false);

	private readonly Thread worker;

	private readonly Thread watchdog;

	private long callStarted;

	private long plannedUntil;

	private int pendingAlert;
	private volatile string pendingOperation = "XInputGetState";
	public string PendingOperation { get { return pendingOperation; } }
	public bool IsRunning { get { return worker.IsAlive || watchdog.IsAlive; } }

	private bool smokeStall;
	internal delegate uint ReadPad(uint slot, out Native.Pad pad);
	private readonly ReadPad readPad;
	private readonly bool dryRun;


	private readonly Stopwatch watch = new Stopwatch();

	public readonly ConcurrentQueue<Item> Events = new ConcurrentQueue<Item>();

	public readonly uint Slot;

	public volatile string Status = "Buscando mando...";

	public volatile bool Connected;

	public volatile bool Faulted;

	public volatile bool Background;

	public volatile bool Recalibrating;

	private long testUntil;

	private readonly string label;

	private int lastRate;
	public volatile bool PreviewPad;
	private volatile PadObservation observedPad;
	public PadObservation ObservedPad { get { return observedPad; } }
	public volatile LinkTrial LinkTest;
	private long nextPad;

	private string lastCpu = "—";

	public bool WaitingOnApi
	{
		get
		{
			long num = Interlocked.Read(ref callStarted);
			if (num > 0)
			{
				return watch.ElapsedMilliseconds + 1 - num >= 180;
			}
			return false;
		}
	}

	public int TestLeft { get { return (int)Math.Max(0L, (Interlocked.Read(ref testUntil) - watch.ElapsedMilliseconds + 999) / 1000); } }

	public Monitor(uint slot, string source, bool simulateSlowCall, ReadPad sample = null)
	{
		Slot = slot;
		label = source;
		worker = new Thread(Run);
		worker.IsBackground = true;
		worker.Name = "ControlDesk XInput";
		watchdog = new Thread(Watch);
		watchdog.IsBackground = true;
		watchdog.Name = "ControlDesk Watch";
		smokeStall = simulateSlowCall;
		dryRun = sample != null;
		readPad = sample ?? Native.XInputGetState;
	}

	private void Add(string type, string detail)
	{
		Events.Enqueue(new Item(type, detail));
	}

	public void Start()
	{
		Add("INICIO", "Mando " + (Slot + 1) + " · conexión indicada: " + label + " · 10 ms en primer plano, 32 ms minimizado; recuperación según las respuestas de Windows.");
		watch.Start();
		worker.Start();
		watchdog.Start();
	}

	public void MotionTest()
	{
		Interlocked.Exchange(ref testUntil, watch.ElapsedMilliseconds + 30000);
		Add("PRUEBA", "30 s: mantener girando un stick sin detenerse. Las pausas al dejar de moverlo no son fallos.");
	}

	public void PlannedReconnect()
	{
		Interlocked.Exchange(ref plannedUntil, watch.ElapsedMilliseconds + 30000);
		Add("RECONEXIÓN MANUAL", "Las pérdidas del mando en los próximos 30 s se marcarán como voluntarias.");
	}

	private void Watch()
	{
		long num = watch.ElapsedMilliseconds;
		while (!stop.WaitOne(50))
		{
			long elapsedMilliseconds = watch.ElapsedMilliseconds;
			long num2 = elapsedMilliseconds - num;
			num = elapsedMilliseconds;
			if (num2 >= 125)
			{
				Add("RELOJ MONITOR", num2 + " ms entre comprobaciones del observador independiente; posible pausa de planificación del PC.");
			}
			if (WaitingOnApi && Interlocked.CompareExchange(ref pendingAlert, 1, 0) == 0)
			{
				Add("LECTURA PENDIENTE", PendingOperation + " lleva al menos 180 ms. Se espera sin duplicar la llamada.");
			}
		}
	}

	private static string Ms(double n)
	{
		return n.ToString("0.0", CultureInfo.InvariantCulture) + " ms";
	}

	private static string GetBattery(uint slot)
	{
		Native.Battery result;
		if (Native.XInputGetBatteryInformation(slot, 0, out result) != 0)
		{
			return "No informada";
		}
		if (result.type == 1)
		{
			return "Con cable (según XInput)";
		}
		if (result.type != 2 && result.type != 3)
		{
			return "No informada";
		}
		if (result.level >= 4)
		{
			return "No informada";
		}
		return (new string[4] { "Agotada", "Baja", "Media", "Alta" })[result.level];
	}

	private void Run()
	{
		double num = 0.0;
		double num2 = -1000.0;
		double num3 = -1.0;
		double num4 = 0.0;
		double num5 = 0.0;
		double num6 = -1000.0;
		long num7 = 1000L;
		long num8 = 0L;
		long num9 = -1000L;
		PollRecovery pacing = new PollRecovery();
		int previousWait = 10;
		bool preciseUsed = false;
		var stats = new PollStats();
		double nextPollAt = 0;
		long recoveryStarted = 0;
		long keepBatteryUntil = 0;
		PollClock clock = null;
		long idle = 0L;
		long kernel = 0L;
		long user = 0L;
		uint num11 = 0u;
		uint num12 = 0u;
		int num13 = 0;
		int num14 = 0;
		int num15 = 0;
		bool flag = false;
		bool flag2 = false;
		bool flag3 = false;
		bool flag4 = false;
		Movement movement = new Movement();
		string text = "No informada";
		try
		{
			clock = new PollClock(stop);
			Native.GetSystemTimes(out idle, out kernel, out user);
			while (!stop.WaitOne(0))
			{
				double totalMilliseconds = watch.Elapsed.TotalMilliseconds;
				double num16 = ((num == 0.0) ? 0.0 : (totalMilliseconds - num));
				num = totalMilliseconds;
				double lateBy = nextPollAt == 0 ? 0 : Math.Max(0, totalMilliseconds - nextPollAt);
				bool behind = Connected && lateBy >= 20;
				pendingOperation = "XInputGetState";
				Interlocked.Exchange(ref pendingAlert, 0);
				Interlocked.Exchange(ref callStarted, watch.ElapsedMilliseconds + 1);
				if (smokeStall)
				{
					smokeStall = false;
					Thread.Sleep(390);
				}
				uint num17;
				Native.Pad pad;
				try
				{
					num17 = readPad(Slot, out pad);
				}
				finally
				{
					Interlocked.Exchange(ref callStarted, 0L);
				}
				double num18 = watch.Elapsed.TotalMilliseconds - totalMilliseconds;
				if (stop.WaitOne(0)) break;
				if (PreviewPad)
				{
					long nowPad=Stopwatch.GetTimestamp();
					if (num17!=0) observedPad=null;
					else if (nowPad>=nextPad)
					{
						nextPad=nowPad+Stopwatch.Frequency/40;
						observedPad=new PadObservation(pad,nowPad);
					}
				}
				var link=LinkTest;
				if (link!=null) link.Record(num18,num17==0,behind);
				if (Connected && num17==0) stats.Push(num16, lateBy, num18);
				if (num18 >= 20) keepBatteryUntil = watch.ElapsedMilliseconds + 1500;
				num4 = Math.Max(num4, num18);
				num5 = Math.Max(num5, num16);
				if (num18 >= 180.0)
				{
					if (num17 == 0)
					{
						Add("LECTURA RECUPERADA", "XInput volvió a responder en " + Ms(num18) + ". No implica que se haya reparado el enlace.");
					}
				}
				if (behind)
				{
					num14++;
					num2 = totalMilliseconds;
					if (totalMilliseconds - num6 >= 500.0)
					{
						Add("PAUSA SONDEO", "El monitor despertó " + Ms(lateBy) + " después de su intervalo programado.");
						num6 = totalMilliseconds;
					}
				}
				if (num18 >= 20.0 && totalMilliseconds - (double)num9 >= 500.0)
				{
					Add("API LENTA", "Consulta XInput " + Ms(num18) + ". No es la latencia del botón.");
					num9 = (long)totalMilliseconds;
				}
				double completed = watch.Elapsed.TotalMilliseconds;
				var transition = pacing.Record(completed, num18, num17 == 0, lateBy, clock.PreciseAvailable, preciseUsed);
				Recalibrating = pacing.Recovering;
				if (transition == PollTransition.Started)
				{
					recoveryStarted = watch.ElapsedMilliseconds;
					Add("COMPROBANDO SONDEO", "Se verifica primero si vuelve al ritmo habitual sin ajustes.");
				}
				else if (transition == PollTransition.Adjusted)
				{
					Add("AJUSTE AUTOMÁTICO", "Objetivo: " + pacing.Cadence(Background && TestLeft == 0) +
						" ms · reloj " + clock.Mode(!Background || pacing.PreciseForJitter) + ". No se desconecta el mando.");
				}
				else if (transition == PollTransition.Calibrated || transition == PollTransition.Restored)
				{
					bool adjusted = transition == PollTransition.Calibrated;
					Add(adjusted ? "CONTROL CALIBRADO" : "SONDEO RESTABLECIDO",
						(adjusted ? "Ritmo del monitor ajustado y verificado. " : "Ritmo del monitor recuperado sin cambios. ") +
						pacing.GoodReads + " lecturas rápidas en " + Ms(completed - pacing.GoodSince) +
						"; atraso máx. " + Ms(pacing.WorstJitter) + "; confirmado tras " + (watch.ElapsedMilliseconds - recoveryStarted) +
						" ms. No mide el retraso dentro del juego.");
				}
				else if (transition == PollTransition.StillSlow)
					Add("SONDEO AÚN INESTABLE", "El monitor sigue comprobando. No se confirma una calibración.");
				else if (transition == PollTransition.FastProbe)
					Add("PRUEBA DE RITMO NORMAL", "Tras estabilizarse el sondeo, ControlDesk vuelve a probar el intervalo habitual.");
				else if (transition == PollTransition.ProbeFailed)
				{
					recoveryStarted = watch.ElapsedMilliseconds;
					Add("RITMO PROTEGIDO", "Regresó el atraso durante la prueba. Se mantiene un intervalo protegido y se probará más tarde.");
				}
				else if (transition == PollTransition.Lost)
				{
					Add("CALIBRACIÓN NO CONFIRMADA", "El mando dejó de responder durante la comprobación.");
				}
				if (num17 == 0)
				{
					if (!Connected)
					{
						Connected = true;
						num8 = 0L;
						Add((!flag) ? "CONECTADO" : (flag4 ? "RECONEXIÓN VOLUNTARIA" : "RECONEXIÓN"), (num3 < 0.0) ? "XInput detectó el mando." : ("Sin mando visible durante " + Ms(totalMilliseconds - num3) + "."));
						flag = true;
						num3 = -1.0;
					}
					bool flag5 = flag2 && num11 != pad.packet;
					if (flag5)
					{
						num13++;
					}
					if (!dryRun && totalMilliseconds >= num8 && totalMilliseconds >= keepBatteryUntil && !pacing.Recovering && !Background)
					{
						pendingOperation = "XInputGetBatteryInformation";
						Interlocked.Exchange(ref pendingAlert, 0);
						Interlocked.Exchange(ref callStarted, watch.ElapsedMilliseconds + 1);
						double batteryStart = watch.Elapsed.TotalMilliseconds;
						string battery;
						try { battery = GetBattery(Slot); }
						finally { Interlocked.Exchange(ref callStarted, 0L); }
						double batteryMs = watch.Elapsed.TotalMilliseconds - batteryStart;
						if (stop.WaitOne(0)) break;
						if (batteryMs >= 20)
						{
							Add("BATERÍA LENTA", "Consulta auxiliar " + Ms(batteryMs) + "; se aplaza la próxima consulta de batería.");
						}
						if (battery != text)
						{
							text = battery;
							Add("BATERÍA", battery);
						}
						num8 = watch.ElapsedMilliseconds + (batteryMs >= 20 ? 20000 : 8000);
					}
					bool flag6 = totalMilliseconds < (double)Interlocked.Read(ref testUntil);
					if (!flag6 && flag3)
					{
						Add("FIN DE PRUEBA", "Terminó la prueba de movimiento.");
					}
					flag3 = flag6;
					double num19 = movement.Check(totalMilliseconds, flag5, flag6, totalMilliseconds - num2 >= 200.0 && num18 < 20.0 && !pacing.Recovering);
					if (num19 > 0.0)
					{
						num15++;
						Add("HUECO DE ENTRADA", Ms(num19) + " entre cambios durante la prueba. Indicio, no prueba de pérdida Bluetooth.");
					}
					num11 = pad.packet;
					flag2 = true;
					Status = "Conectado · batería: " + text + " · cambios/s: " + lastRate + " · CPU: " + lastCpu;
				}
				else
				{
					if (Connected)
					{
						Connected = false;
						num3 = totalMilliseconds;
						flag4 = totalMilliseconds < (double)Interlocked.Read(ref plannedUntil);
						Add((num17 != 1167) ? "ENTRADA NO DISPONIBLE" : (flag4 ? "DESCONEXIÓN VOLUNTARIA" : "DESCONEXIÓN"), "XInput " + num17 + (flag4 ? ". Marcada como intencional." : ". No se puede confirmar la causa."));
					}
					if (num17 != num12 && (num17 != 1167 || !flag))
					{
						Add((num17 == 1167) ? "ESPERANDO MANDO" : "ERROR XINPUT", "Código " + num17 + ".");
					}
					text = "No informada";
					flag2 = false;
					movement.Reset();
					Status = "Mando no disponible · XInput " + num17 + " · CPU: " + lastCpu;
				}
				num12 = num17;
				if (totalMilliseconds >= (double)num7)
				{
					long idle2, kernel2, user2;
					if (Native.GetSystemTimes(out idle2, out kernel2, out user2))
					{
						long num20 = kernel2 - kernel + user2 - user;
						if (num20 > 0)
						{
							lastCpu = (100.0 * Math.Max(0.0, Math.Min(1.0, 1.0 - (double)(idle2 - idle) / (double)num20))).ToString("0", CultureInfo.InvariantCulture) + "%";
						}
						idle = idle2;
						kernel = kernel2;
						user = user2;
					}
					lastRate = num13;
					Add("MUESTRA", "Estado=" + (Connected ? "conectado" : "sin lectura") + "; cambios=" + num13 + "; huecos=" + num15 + "; pausas=" + num14 + "; sondeo máx=" + Ms(num5) + "; consulta máx=" + Ms(num4) + "; CPU=" + lastCpu + "; objetivo=" + previousWait + " ms; reloj=" + (preciseUsed ? "preciso" : "estándar") + stats.ReadReset());
					num7 = (long)totalMilliseconds + 1000;
					num13 = (num15 = (num14 = 0));
					num5 = (num4 = 0.0);
				}
				bool background = Background && !flag3;
				previousWait = pacing.Delay(background);
				double nowWait = watch.Elapsed.TotalMilliseconds;
				nextPollAt = PollClock.Due(totalMilliseconds, nowWait, previousWait, !Connected || num18 >= 20);
				preciseUsed = Connected && clock.PreciseAvailable && (!background || pacing.PreciseForJitter);
				clock.Wait(nextPollAt - watch.Elapsed.TotalMilliseconds, preciseUsed);
				preciseUsed = preciseUsed && clock.PreciseAvailable;
			}
		}
		catch (Exception ex)
		{
			Faulted = true;
			Connected = false;
			Status = "Error del monitor";
			Add("ERROR", ex.GetType().Name + ": " + ex.Message);
		}
		finally { if (clock != null) clock.Dispose(); }
	}

	public void Dispose()
	{
		stop.Set();
		bool flag = worker.Join(300);
		if (watchdog.Join(100) && flag)
		{
			stop.Dispose();
		}
	}
}
