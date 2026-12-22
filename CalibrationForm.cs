using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

internal sealed class CalibrationForm : Form
{
    internal Action<Control> StyleChild;
    private readonly Func<Monitor> getMonitor;
    private readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    private readonly Label stickStatus=new Label(), linkStatus=new Label(), result=new Label(), chosen=new Label();
    private readonly Label leftXY=new Label(), rightXY=new Label();
    private readonly StickGraph left=new StickGraph(), right=new StickGraph();
    private Button startCenter,startRange, btButton, usbButton, copyButton;
    private readonly Button accessories, joy, bluetooth, help;
    private StickStudy study=new StickStudy();
    private long stamp, phaseEnds;
    private int phase;
    private bool corrected;
    private LinkTrial active;
    private TrialResult bt, usb;
    private string label;
    private Monitor bound;

    internal CalibrationForm(Func<Monitor> monitor, Action startMonitor)
    {
        getMonitor=monitor;
        Text="ControlDesk · Calibración y conexión"; Width=920; Height=650; MinimumSize=new Size(810,550);
        Font=new Font("Segoe UI",10F); StartPosition=FormStartPosition.CenterParent;
        var tabs=new TabControl { Dock=DockStyle.Fill };
        var sticks=new TabPage("Sticks y zona muerta");
        var methods=new TabPage("Conexión y herramientas");
        tabs.TabPages.Add(sticks);tabs.TabPages.Add(methods);Controls.Add(tabs);
        var a=Page(sticks);
        AddLabel(a,"Prueba de sticks: mide reposo y recorrido sin cambiar el mando ni el juego.");
        Row(a,Btn("Iniciar lectura",startMonitor),
            startCenter=Btn("1. Medir centro (3 s)",delegate { Begin(1); }),
            startRange=Btn("2. Medir recorrido (10 s)",delegate { Begin(2); }),
            Btn("Vista cruda / centrada",delegate { corrected=!corrected; UpdateView(); }));
        Add(a,stickStatus);
        var graphs=new FlowLayoutPanel { AutoSize=true,WrapContents=false,Margin=new Padding(4,6,4,6) };
        AddGraph(graphs,"Izquierdo",left,leftXY);
        AddGraph(graphs,"Derecho",right,rightXY);
        a.Controls.Add(graphs);
        AddLabel(a,"Centro: suelta los dos sticks. Recorrido: llega hasta los cuatro topes de cada stick y haz varias vueltas.");
        Add(a,result);
        Row(a,copyButton=Btn("Copiar resultado",delegate { CopyResult(); }),
            Btn("Calibrar en Accesorios de Xbox",delegate { XboxAccessories(); }),
            Btn("Abrir prueba de Windows",delegate { OpenJoy(); }),
            Btn("Controles de Rocket League",delegate { Shell("https://www.epicgames.com/help/c-37599050/c-32343914/rocket-league-a13334808"); }));

        var b=Page(methods);
        AddLabel(b,"Comparación Bluetooth / USB: usa el mismo mando y entrenamiento. No cambies otros ajustes entre pruebas.");
        AddLabel(b,"Bluetooth: desconecta el cable. USB: usa cable de datos y comprueba que estás jugando por cable. El modo que selecciones aquí es una etiqueta, no una detección automática.");
        Row(b,Btn("Iniciar lectura",startMonitor),
            btButton=Btn("Medir Bluetooth (30 s)",delegate { BeginTrial("Bluetooth"); }),
            usbButton=Btn("Medir USB (30 s)",delegate { BeginTrial("USB"); }),
            Btn("Cancelar prueba",delegate { CancelTrial(); }));
        Add(b,linkStatus);Add(b,chosen);
        AddLabel(b,"Abre solo la herramienta que corresponda: para el centro del stick, Accesorios. Para cortes, Bluetooth o ayuda de Windows. Haz cambios de firmware o enlace fuera de la partida.");
        Row(b,accessories=Btn("Accesorios Xbox / firmware",delegate { XboxAccessories(); }),
            joy=Btn("Controladores de juego",delegate { OpenJoy(); }),
            bluetooth=Btn("Ajustes de Bluetooth",delegate { Shell("ms-settings:bluetooth"); }),
            help=Btn("Solucionador de Windows",delegate { Shell("ms-contact-support://search?query=Bluetooth%20troubleshooter"); }));
        AddLabel(b,"Accesorios: conecta USB de datos, abre … y busca Recalibración u opciones de actualización si tu modelo las ofrece. Windows: en Propiedades usa Prueba; Calibrar, si existe, es para mandos compatibles con ese panel y no garantiza un cambio en XInput.");
        Row(b,Btn("Ayuda oficial Xbox",delegate { Shell("https://news.xbox.com/en-us/2024/02/14/xbox-february-update-rolls-out-2024/"); }),
              Btn("Ayuda oficial Bluetooth",delegate { Shell("https://support.microsoft.com/es-es/windows/hardware/bluetooth/troubleshoot-bluetooth-not-connecting-in-windows"); }));
        timer.Interval=60;
        timer.Tick+=delegate { UpdateView(); };
        Shown+=delegate { UpdateView();timer.Start(); };
        FormClosed+=delegate { timer.Stop();timer.Dispose();Detach(); };
    }

    private static FlowLayoutPanel Page(TabPage page)
    {
        var flow=new FlowLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,
                                       WrapContents=false,Padding=new Padding(14) };
        page.Controls.Add(flow);
        return flow;
    }
    private static void AddLabel(FlowLayoutPanel f,string text) { Add(f,new Label { Text=text }); }
    private static void Add(FlowLayoutPanel f,Label l)
    {
        l.AutoSize=true;l.MaximumSize=new Size(740,0);l.Margin=new Padding(4,6,4,6);f.Controls.Add(l);
    }
    private static void Row(FlowLayoutPanel parent,params Button[] controls)
    {
        var f=new FlowLayoutPanel {AutoSize=true, WrapContents=true, MaximumSize=new Size(760,0)};
        f.Controls.AddRange(controls);parent.Controls.Add(f);
    }
    private static Button Btn(string text,Action handler)
    {
        var b=new ControlDeskAppearance.MotionButton {Text=text,AutoSize=true,Padding=new Padding(7,4,7,4)};
        b.Click+=delegate { handler(); };
        return b;
    }
    private static void AddGraph(FlowLayoutPanel parent,string name,StickGraph graph,Label xy)
    {
        var group=new GroupBox {Text=name,Width=255,Height=214,Margin=new Padding(4)};
        xy.AutoSize=false;xy.Dock=DockStyle.Bottom;xy.Height=24;xy.TextAlign=ContentAlignment.MiddleCenter;
        graph.Dock=DockStyle.Fill;group.Controls.Add(graph);group.Controls.Add(xy);parent.Controls.Add(group);
    }

    private void Detach()
    {
        if (bound==null) return;
        bound.PreviewPad=false;
        if (ReferenceEquals(bound.LinkTest,active)) bound.LinkTest=null;
        active=null;bound=null;phase=0;stamp=0;
    }
    private PadObservation Live()
    {
        var s=bound==null?null:bound.ObservedPad;
        if (s==null || Stopwatch.GetTimestamp()-s.Stamp>Stopwatch.Frequency/3) return null;
        return s;
    }
    private void UpdateView()
    {
        Monitor m=getMonitor();
        if (!ReferenceEquals(bound,m))
        {
            Detach();
            bound=m;
            if (bound!=null) bound.PreviewPad=true;
        }
        PadObservation s=Live();
        string remaining="";
        if (phase!=0)
        {
            long now=Stopwatch.GetTimestamp();
            if (now>=phaseEnds)
            {
                phase=0;
                result.Text=study.Report();
            }
            else
            {
                remaining=" · "+Math.Max(1,(int)Math.Ceiling((phaseEnds-now)/(double)Stopwatch.Frequency))+" s";
                if (s!=null && stamp!=s.Stamp)
                {
                    stamp=s.Stamp;
                    if (phase==1) study.Center(s.Pad);else study.Range(s.Pad);
                }
            }
        }
        bool available=s!=null;
        if (available)
        {
            Native.Pad p=s.Pad;
            PointFloat lc=corrected?study.Preview(0,p.lx,p.ly):new PointFloat(p.lx/32768.0,p.ly/32768.0);
            PointFloat rc=corrected?study.Preview(2,p.rx,p.ry):new PointFloat(p.rx/32768.0,p.ry/32768.0);
            left.Set(lc,true);right.Set(rc,true);
            leftXY.Text=String.Format("X: {0}     Y: {1}",p.lx,p.ly);
            rightXY.Text=String.Format("X: {0}     Y: {1}",p.rx,p.ry);
        }
        else {left.Set(new PointFloat(),false);right.Set(new PointFloat(),false);leftXY.Text=rightXY.Text="Sin muestra actual";}
        startCenter.Enabled=available && phase==0;
        startRange.Enabled=available && phase==0;
        btButton.Enabled=usbButton.Enabled=available && active==null;
        copyButton.Enabled=study.HasCenter || bt!=null || usb!=null;
        string mode=corrected?"vista centrada (solo aquí)":"vista cruda";
        stickStatus.Text=(available ? "Mando "+(bound.Slot+1)+" · "+mode : "Sin lectura reciente. Inicia el registro y comprueba el mando.")+remaining;
        if (active!=null)
        {
            linkStatus.Text="Midiendo "+label+" · "+active.SecondsLeft+" s";
            if (active.SecondsLeft==0)
            {
                if (label=="Bluetooth") bt=active.Read();else usb=active.Read();
                CancelTrial();
            }
        }
        else
            linkStatus.Text=(bt==null?"Bluetooth: pendiente.":"Bluetooth: "+bt.Describe())+
                            Environment.NewLine+(usb==null?"USB: pendiente.":"USB: "+usb.Describe());
        chosen.Text=TrialResult.Compare(bt,usb);
    }
    private void Begin(int what)
    {
        if (Live()==null) return;
        if (what==1) study=new StickStudy();
        phase=what;
        phaseEnds=Stopwatch.GetTimestamp()+(what==1?3L:10L)*Stopwatch.Frequency;
        stamp=0;
        result.Text=what==1?"Midiendo el centro. No toques los sticks.":"Midiendo alcance. Llévalos a los cuatro topes.";
    }
    private void BeginTrial(string transport)
    {
        if (Live()==null || active!=null) return;
        if (bound.LinkTest!=null) { MessageBox.Show(this,"Termina la medición del asistente antes de iniciar otra.");return; }
        label=transport;active=new LinkTrial(30);bound.LinkTest=active;
    }
    private void CancelTrial()
    {
        if (bound!=null && ReferenceEquals(bound.LinkTest,active)) bound.LinkTest=null;
        active=null;
    }
    private void CopyResult()
    {
        var report=new StringBuilder();
        report.AppendLine(study.Report());
        if (bt!=null) report.AppendLine("Bluetooth: "+bt.Describe());
        if (usb!=null) report.AppendLine("USB: "+usb.Describe());
        if (bt!=null && usb!=null) report.AppendLine(TrialResult.Compare(bt,usb));
        try { Clipboard.SetText(report.ToString()); } catch (Exception ex) { ShowError(ex); }
    }
    private void ShowError(Exception ex) { MessageBox.Show(this,ex.Message,"No se pudo abrir o copiar"); }
    private void OpenJoy()
    {
        try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"control.exe"),"joy.cpl") {UseShellExecute=true}); }
        catch (Exception ex) { ShowError(ex); }
    }
    private void XboxAccessories()
    {
        try
        {
            bool installed=false;
            try
            {
                // The shell apps folder lists installed AppUserModelIDs, not arbitrary commands.
                Type shell=Type.GetTypeFromProgID("Shell.Application");
                object obj=Activator.CreateInstance(shell);
                object apps=shell.InvokeMember("NameSpace",System.Reflection.BindingFlags.InvokeMethod,null,obj,new object[]{"shell:AppsFolder"});
                if(apps!=null)
                {
                    object item=apps.GetType().InvokeMember("ParseName",System.Reflection.BindingFlags.InvokeMethod,null,apps,
                        new object[]{"Microsoft.XboxDevices_8wekyb3d8bbwe!App"});
                    installed=item!=null;
                    if (item!=null && System.Runtime.InteropServices.Marshal.IsComObject(item)) System.Runtime.InteropServices.Marshal.ReleaseComObject(item);
                    if (System.Runtime.InteropServices.Marshal.IsComObject(apps)) System.Runtime.InteropServices.Marshal.ReleaseComObject(apps);
                }
                if (System.Runtime.InteropServices.Marshal.IsComObject(obj)) System.Runtime.InteropServices.Marshal.ReleaseComObject(obj);
            }
            catch { installed=false; }
            if(installed)
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                    @"shell:AppsFolder\Microsoft.XboxDevices_8wekyb3d8bbwe!App") {UseShellExecute=true});
            else Shell("ms-windows-store://pdp/?productid=9NBLGGH30XJ3");
        }
        catch(Exception ex) {ShowError(ex);}
    }
    private void Shell(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) {UseShellExecute=true}); }
        catch(Exception ex) {ShowError(ex);}
    }

    private sealed class StickGraph : Panel
    {
        private PointFloat point;
        private bool connected;
        internal StickGraph() { DoubleBuffered=true; }
        internal void Set(PointFloat p,bool ok)
        {
            if(connected!=ok || Math.Abs(p.X-point.X)>.001 || Math.Abs(p.Y-point.Y)>.001){point=p;connected=ok;Invalidate();}
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float x=Width/2f,y=Height/2f,r=Math.Min(x,y)-13;
            if(r<5)return;
            using(var line=new Pen(SystemColors.GrayText))
            {
                g.DrawEllipse(line,x-r,y-r,r*2,r*2);
                g.DrawEllipse(line,x-r*.25f,y-r*.25f,r*.5f,r*.5f);
                g.DrawLine(line,x-r,y,x+r,y);g.DrawLine(line,x,y-r,x,y+r);
            }
            if(connected)
            {
                float px=x+r*(float)point.X, py=y-r*(float)point.Y;
                using(var dot=new SolidBrush(Color.DeepSkyBlue))g.FillEllipse(dot,px-6,py-6,12,12);
            }
        }
    }
}
