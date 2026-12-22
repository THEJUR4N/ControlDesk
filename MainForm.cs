using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

internal sealed class MainForm : Form
{
	private readonly ComboBox source = new ComboBox();

	private readonly ComboBox slot = new ComboBox();

	private readonly Button start;

	private readonly Button motion;

	private readonly Button mark;

	private readonly Button folder;

	private readonly Button planned;

	private readonly Label status = new Label();

	private readonly ListView list = new AnimationList();

	private readonly Timer timer = new Timer();

	private readonly string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ControlDesk", "Registros");

	private Monitor monitor;
	private CalibrationForm calibration;
	private AppearanceController appearance;
	private ConnectionWizard connectionWizard;
	private Monitor retiring;
	private long nextTrim;
	private const int MaxVisible = 600;
	private static readonly long WindowTicks = 300L * Stopwatch.Frequency;

	private StreamWriter log;

	private bool hotkey;

	private bool preview;

	private string file;

	public MainForm(bool previewMode, int resumeSlot = -1, string resumeMode = null, bool previewTools = false, bool previewConnection = false)
	{
		preview = previewMode;
		base.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		Text = "ControlDesk 1.15 · Diagnóstico de mando Xbox";
		MinimumSize = new Size(760, 470);
		base.Size = new Size(1010, 590);
		base.StartPosition = FormStartPosition.CenterScreen;
		base.WindowState = FormWindowState.Maximized;
		Font = new Font("Segoe UI", 10f);
		AnimationSurface tableLayoutPanel = new AnimationSurface
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			RowCount = 4,
			Padding = new Padding(14)
		};
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		base.Controls.Add(tableLayoutPanel);
		FlowLayoutPanel flowLayoutPanel = new AnimationRow
		{
			Dock = DockStyle.Top,
			AutoSize = true,
			WrapContents = true,
			Padding = new Padding(0, 0, 0, 6)
		};
		source.DropDownStyle = ComboBoxStyle.DropDownList;
		source.Width = 124;
		source.Items.AddRange(new object[4] { "Bluetooth", "USB", "Adaptador Xbox", "Sin especificar" });
		source.SelectedIndex = 0;
		slot.DropDownStyle = ComboBoxStyle.DropDownList;
		slot.Width = 96;
		slot.Items.AddRange(new object[4] { "Mando 1", "Mando 2", "Mando 3", "Mando 4" });
		slot.SelectedIndex = 0;
		EventHandler click = delegate
		{
			if (monitor == null)
			{
				StartLog();
			}
			else
			{
				StopLog();
			}
		};
		start = Button("Iniciar registro", click);
		motion = Button("Probar 30 s", delegate
		{
			if (monitor != null && monitor.Connected)
			{
				monitor.MotionTest();
			}
		});
		mark = Button("Marcar tirón", delegate
		{
			Mark("botón");
		});
		folder = Button("Abrir registros", delegate
		{
			try
			{
				Directory.CreateDirectory(dir);
				Process.Start(new ProcessStartInfo(dir)
				{
					UseShellExecute = true
				});
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, ex.Message, "No se pudo abrir la carpeta");
			}
		});
		planned = Button("Voy a reconectar", delegate
		{
			if (monitor != null)
			{
				monitor.PlannedReconnect();
			}
		});
		var controls = Button("Calibración y conexión", OpenCalibration);
		var look = Button("Apariencia", delegate { if (appearance!=null) appearance.Open(); });
		var connection = Button("Diagnosticar y corregir", delegate
		{
			if(connectionWizard!=null && !connectionWizard.IsDisposed) { connectionWizard.Activate(); return; }
			connectionWizard=new ConnectionWizard(delegate { return monitor; }, delegate { if(monitor==null) StartLog(); },
				delegate { Mark("asistente"); });
			connectionWizard.Icon=Icon;
			if(appearance!=null) connectionWizard.StyleChild=appearance.Style;
			if(appearance!=null) appearance.Style(connectionWizard);
			connectionWizard.Show(this);
		});
		flowLayoutPanel.Controls.AddRange(new Control[] { source, slot, start, motion, mark, planned, folder, connection, controls, look });
		tableLayoutPanel.Controls.Add(flowLayoutPanel, 0, 0);
		status.AutoSize = true;
		status.Padding = new Padding(0, 6, 0, 8);
		tableLayoutPanel.Controls.Add(status, 0, 1);
		list.View = View.Details;
		list.FullRowSelect = true;
		list.Dock = DockStyle.Fill;
		list.Columns.Add("Hora local", 108);
		list.Columns.Add("Evento", 220);
		list.Columns.Add("Detalle", 640);
		tableLayoutPanel.Controls.Add(list, 0, 2);
		Label control = new Label
		{
			Dock = DockStyle.Top,
			AutoSize = true,
			MaximumSize = new Size(900, 0),
			Padding = new Padding(0, 8, 0, 0),
			Text = "Vista: últimos 5 minutos. El CSV guarda el registro completo. Juega normalmente y marca los tirones. Para buscar huecos, usa la prueba moviendo un stick continuamente. Los avisos confirman el sondeo, no la latencia del juego."
		};
		tableLayoutPanel.Controls.Add(control, 0, 3);
		timer.Interval = 350;
		timer.Tick += delegate
		{
			Drain();
		};
		base.Shown += delegate
		{
			timer.Start();
			if (!preview && resumeSlot >= 0 && resumeSlot < slot.Items.Count && source.Items.Contains(resumeMode))
			{
				slot.SelectedIndex = resumeSlot;
				source.SelectedItem = resumeMode;
				StartLog();
			}
			if (preview)
			{
				StartLog();
				if (previewTools) OpenCalibration(null,EventArgs.Empty);
				if (previewConnection) connection.PerformClick();
				Timer exit = new Timer
				{
					Interval = 3500
				};
				exit.Tick += delegate
				{
					exit.Stop();
					exit.Dispose();
					Close();
				};
				exit.Start();
			}
		};
		SetControls();
		appearance = new AppearanceController(this, tableLayoutPanel);
	}

	private void OpenCalibration(object sender, EventArgs e)
	{
		if (calibration!=null && !calibration.IsDisposed){calibration.Activate();return;}
		calibration=new CalibrationForm(delegate { return monitor; }, delegate { if (monitor==null) StartLog(); });
		calibration.Icon=Icon;
		if(appearance!=null) calibration.StyleChild=appearance.Style;
		if (appearance!=null) appearance.Style(calibration);
		calibration.Show(this);
	}

	private Button Button(string text, EventHandler click)
	{
		Button button = new ControlDeskAppearance.MotionButton();
		button.Text = text;
		button.AutoSize = true;
		button.Height = 34;
		button.Padding = new Padding(4, 0, 4, 0);
		Button button2 = button;
		button2.Click += click;
		return button2;
	}

	private void SetControls()
	{
		bool flag = monitor != null;
		bool finishing = retiring != null && retiring.IsRunning;
		start.Enabled = !finishing;
		ComboBox comboBox = source;
		bool enabled = (slot.Enabled = !flag);
		comboBox.Enabled = enabled;
		start.Text = flag ? "Detener registro" : (finishing ? "Cerrando lectura anterior" : "Iniciar registro");
		Button button = mark;
		bool enabled2 = (planned.Enabled = flag);
		button.Enabled = enabled2;
		motion.Enabled = flag && monitor.Connected && monitor.TestLeft == 0;
		status.Text = (flag ? ((monitor.WaitingOnApi ? "Esperando respuesta de XInput" : monitor.Status) + (monitor.Recalibrating ? " · comprobando sondeo" : "") + ((monitor.TestLeft > 0) ? (" · prueba: " + monitor.TestLeft + " s") : "") + (hotkey ? " · Ctrl+Alt+F10 marca un tirón" : " · usa el botón Marcar tirón")) : ((file == null) ? "Listo para iniciar · selecciona el tipo de conexión" : ("Registro guardado · " + Path.GetFileName(file))));
	}

	private void StartLog()
	{
		if (retiring != null && retiring.IsRunning) return;
		retiring = null;
		try
		{
			string text = (preview ? Path.Combine(Path.GetTempPath(), "ControlDesk-Test") : dir);
			Directory.CreateDirectory(text);
			string path = Path.Combine(text, string.Concat(DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), "-", source.SelectedItem, ".csv"));
			log = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
			log.WriteLine("Hora ISO local;Evento;Detalle");
			log.Flush();
			file = path;
			// Keep events younger than five minutes across sessions.
			timer.Interval = 350;
			monitor = new Monitor((uint)slot.SelectedIndex, source.Text, preview);
			monitor.Start();
			if (!preview)
			{
				hotkey = Native.RegisterHotKey(base.Handle, 31, 16387u, 121u);
			}
			timer.Start();
			SetControls();
		}
		catch (Exception ex)
		{
			if (log != null)
			{
				log.Dispose();
				log = null;
			}
			if (!preview)
			{
				MessageBox.Show(this, ex.Message, "No se pudo iniciar el registro");
			}
		}
	}

	private void Mark(string via)
	{
		if (monitor != null)
		{
			var trial=monitor.LinkTest;
			if(trial!=null) trial.Mark();
			monitor.Events.Enqueue(new Item("TIRÓN NOTADO", "Marca manual (" + via + "). Compárala con la actividad de la misma hora."));
		}
	}

	private static string Quote(string s)
	{
		return "\"" + s.Replace("\"", "\"\"") + "\"";
	}

	private void WriteRows()
	{
		if (monitor == null || log == null || monitor.Events.IsEmpty)
		{
			return;
		}
		list.BeginUpdate();
		try
		{
			Item result;
			while (monitor.Events.TryDequeue(out result))
			{
				log.WriteLine(Quote(result.Time.ToString("o")) + ";" + Quote(result.Type) + ";" + Quote(result.Detail));
				if (result.Type != "MUESTRA")
				{
					if (Expired(result.Stamp, Stopwatch.GetTimestamp())) continue;
					ListViewItem item = new ListViewItem(new string[3]
					{
						result.Time.ToString("HH:mm:ss.fff"),
						result.Type,
						result.Detail
					});
					item.Tag = result.Stamp;
					list.Items.Insert(0, item);
					if (list.Items.Count > MaxVisible)
					{
						list.Items.RemoveAt(list.Items.Count - 1);
					}
				}
			}
			log.Flush();
		}
		finally
		{
			list.EndUpdate();
		}
	}

	internal static bool Expired(long stamp, long now)
	{
		return now - stamp > WindowTicks;
	}

	internal static void TrimRows(ListView rows, long now)
	{
		// The watchdog and worker enqueue independently, so check the
		// bounded list rather than assuming strict timestamp order.
		for (int i = rows.Items.Count - 1; i >= 0; i--)
		{
			if (Expired((long)rows.Items[i].Tag, now)) rows.Items.RemoveAt(i);
		}
	}

	private void Drain()
	{
		try
		{
			if (monitor != null)
			{
				monitor.Background = base.WindowState == FormWindowState.Minimized;
			}
			WriteRows();
			long now = Stopwatch.GetTimestamp();
			if (now >= nextTrim)
			{
				nextTrim = now + Stopwatch.Frequency;
				TrimRows(list, now);
			}
			if (retiring != null && !retiring.IsRunning) retiring = null;
			SetControls();
			if (monitor != null && monitor.Faulted)
			{
				StopLog();
			}
		}
		catch (Exception ex)
		{
			StopLog();
			status.Text = "Error al guardar el registro: " + ex.Message;
		}
	}

	private void StopLog()
	{
		timer.Interval = 1000;
		if (hotkey)
		{
			Native.UnregisterHotKey(base.Handle, 31);
			hotkey = false;
		}
		string text = null;
		if (monitor != null)
		{
			monitor.Dispose();
			if (monitor.IsRunning) retiring = monitor;
			monitor.Events.Enqueue(new Item("FIN", "Registro detenido."));
			try
			{
				WriteRows();
			}
			catch (Exception ex)
			{
				text = ex.Message;
			}
			monitor = null;
		}
		if (log != null)
		{
			try
			{
				log.Dispose();
			}
			catch (Exception ex2)
			{
				text = ex2.Message;
			}
			log = null;
		}
		SetControls();
		if (text != null)
		{
			status.Text = "Error al guardar: " + text;
		}
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 786 && m.WParam.ToInt32() == 31)
		{
			Mark("Ctrl+Alt+F10");
		}
		base.WndProc(ref m);
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if (calibration!=null && !calibration.IsDisposed) calibration.Close();
		if (connectionWizard!=null && !connectionWizard.IsDisposed) connectionWizard.Close();
		timer.Stop();
		StopLog();
		timer.Dispose();
		base.OnFormClosing(e);
	}
}
