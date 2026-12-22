using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal sealed class ConnectionWizard : Form
{
    internal Action<Control> StyleChild;
    private readonly Func<Monitor> getMonitor;
    private readonly Action startMonitor, mark;
    private readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    private readonly ComboBox lengths = new ComboBox(), corrections = new ComboBox();
    private readonly Label prompt = new Label(), ble = new Label();
    private readonly TextBox output = new TextBox();
    private readonly Button next, fix, tag;
    private readonly TrialResult[] runs=new TrialResult[5];
    private LinkTrial trial;
    private Monitor bound;
    private int step;
    private int initialSlot=-1;
    private string correction;
    private bool probing;
    private string bleText="Parámetros BLE: pendientes.";

    internal ConnectionWizard(Func<Monitor> get, Action start, Action markHitch)
    {
        getMonitor=get; startMonitor=start; mark=markHitch;
        Text="ControlDesk · Diagnosticar y corregir"; Size=new Size(930,680);
        MinimumSize=new Size(790,550); StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Segoe UI",10f);
        var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(14)};
        for(int i=0;i<6;i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Controls.Add(layout);
        var intro=new Label {AutoSize=true,MaximumSize=new Size(735,0),Text=ConnectionEvidence.Describe(),Padding=new Padding(0,3,0,8)};
        layout.Controls.Add(intro,0,0);
        lengths.DropDownStyle=ComboBoxStyle.DropDownList;
        lengths.Items.AddRange(new object[]{"60 s","120 s","300 s"});
        lengths.SelectedIndex=0; lengths.Width=95;
        next=Btn("Medir",Begin);tag=Btn("Marcar tirón",mark);
        Row(layout,1,new Label {Text="Cada ronda:",AutoSize=true,Padding=new Padding(0,8,0,0)},lengths,next,tag,Btn("Reiniciar diagnóstico",Reset));
        prompt.AutoSize=true;prompt.MaximumSize=new Size(735,0); layout.Controls.Add(prompt,0,2);
        corrections.DropDownStyle=ComboBoxStyle.DropDownList;
        corrections.Width=325;
        corrections.Items.AddRange(new object[]{"Ajustar interferencia (distancia o USB 3)","Volver a emparejar desde Ajustes","Revisar firmware en Accesorios Xbox","Revisar controlador o ahorro de energía","Otro cambio único y reversible"});
        corrections.SelectedIndex=0;
        corrections.SelectedIndexChanged+=delegate { UpdateButtons(); };
        fix=Btn("Ya apliqué un cambio",ConfirmChange);
        Row(layout,3,corrections,Btn("Abrir ayuda del cambio",FixHelp),fix);
        Row(layout,4,Btn("Leer enlace Xbox Bluetooth LE",Probe),Btn("Probar teclado inalámbrico",delegate {using(var keyboard=new KeyboardCheck()){if(StyleChild!=null)StyleChild(keyboard);keyboard.ShowDialog(this);}}),
            Btn("Copiar informe",delegate {try {Clipboard.SetText(output.Text+Environment.NewLine+bleText);} catch(Exception) {MessageBox.Show(this,"No se pudo copiar.");}}));
        ble.AutoSize=true;ble.MaximumSize=new Size(735,0);ble.Text=bleText;
        layout.Controls.Add(ble,0,5);
        output.Multiline=true;output.ReadOnly=true;output.ScrollBars=ScrollBars.Vertical;output.Dock=DockStyle.Fill;
        layout.Controls.Add(output,0,6);
        timer.Interval=300;timer.Tick+=delegate { RefreshTest(); };timer.Start();
        FormClosed+=delegate { timer.Stop();timer.Dispose();Detach(); };
        Render();
    }
    private static Button Btn(string text,Action action)
    {
        var b=new ControlDeskAppearance.MotionButton {AutoSize=true,Text=text,Padding=new Padding(4,2,4,2)};
        b.Click+=delegate {action();};return b;
    }
    private static void Row(TableLayoutPanel layout,int row,params Control[] widgets)
    {
        var f=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Top,WrapContents=true};f.Controls.AddRange(widgets);layout.Controls.Add(f,0,row);
    }
    private static string Stage(int i)
    {
        return new[]{"Bluetooth inicial","Cable USB de datos","Bluetooth repetido","Bluetooth después 1","Bluetooth después 2"}[i];
    }
    private void Begin()
    {
        if(step>=5 || trial!=null || step>=3 && correction==null)return;
        Monitor m=getMonitor();
        if(m==null)
        {
            startMonitor(); m=getMonitor();
            if(m==null || !m.Connected) {prompt.Text="Registro iniciado. Espera a que detecte el mando y pulsa Medir.";return;}
        }
        if(!m.Connected) {prompt.Text="No hay mando disponible en XInput.";return;}
        if(m.LinkTest!=null) {prompt.Text="Ya hay otra medición activa. Termínala antes de continuar.";return;}
        if(initialSlot>=0 && m.Slot!=initialSlot) {prompt.Text="Usa la misma ranura XInput o reinicia el diagnóstico.";return;}
        if(initialSlot<0) initialSlot=(int)m.Slot;
        bound=m;
        trial=new LinkTrial(new[]{60,120,300}[lengths.SelectedIndex]);
        bound.LinkTest=trial;
        Render();
    }
    private void Detach()
    {
        if(bound!=null && ReferenceEquals(bound.LinkTest,trial))bound.LinkTest=null;
        bound=null;trial=null;
    }
    private void RefreshTest()
    {
        if(trial==null) return;
        if(!ReferenceEquals(getMonitor(),bound))
        {
            Detach(); Render(); prompt.Text="Se interrumpió el registro. Repite esta ronda.";return;
        }
        if(trial.SecondsLeft>0) {prompt.Text="Midiendo "+Stage(step)+": "+trial.SecondsLeft+" s. Marca tus tirones sin dejar el juego.";return;}
        runs[step++]=trial.Read();Detach();Render();
    }
    private void ConfirmChange()
    {
        if(step!=3 || trial!=null || ConnectionEvidence.Compare(runs[0],runs[1],runs[2])!=1) return;
        correction=corrections.SelectedItem.ToString();OutputRefresh();UpdateButtons();
    }
    private void UpdateButtons()
    {
        lengths.Enabled=step==0 && trial==null;
        next.Enabled=step<5 && trial==null && (step<3 || correction!=null);
        tag.Enabled=trial!=null;
        fix.Enabled=step==3 && trial==null && correction==null && ConnectionEvidence.Compare(runs[0],runs[1],runs[2])==1;
        corrections.Enabled=correction==null;
        next.Text=step<5 ? "Medir "+Stage(step) : "Mediciones completas";
        if(trial!=null)prompt.Text="Midiendo "+Stage(step)+"...";
        else if(step==0)prompt.Text="Conecta el mando por Bluetooth, sin cable, antes de medir.";
        else if(step==1)prompt.Text="Conéctalo con un cable USB de datos. Asegúrate de que el mando funciona por cable, no solo carga.";
        else if(step==2)prompt.Text="Quita el cable; espera a que se conecte por Bluetooth antes de medir.";
        else if(step==3 && correction==null)prompt.Text=fix.Enabled ? "Elige un solo cambio, aplícalo fuera de partida y confírmalo para repetir Bluetooth." : "Sigue la recomendación del informe. No se propondrá modificar Bluetooth si la prueba no lo aisló.";
        else if(step<5)prompt.Text="Conserva el mismo ajuste y repite el entrenamiento por Bluetooth.";
        else prompt.Text="Pruebas completadas. Puedes copiar el informe.";
    }
    private void FixHelp()
    {
        string target;
        switch(corrections.SelectedIndex)
        {
            case 1:target="ms-settings:bluetooth";break;
            case 2:target="ms-windows-store://pdp/?productid=9NBLGGH30XJ3";break;
            case 3:target="https://support.microsoft.com/es-es/windows/hardware/bluetooth/bluetooth-keeps-disconnecting-in-windows";break;
            default:target="https://support.microsoft.com/es-es/windows/hardware/bluetooth/fix-bluetooth-problems-in-windows";break;
        }
        try{Process.Start(new ProcessStartInfo(target){UseShellExecute=true});}
        catch(Exception){MessageBox.Show(this,"No se pudo abrir la herramienta.");}
    }
    private void Reset()
    {
        if((trial!=null || step>0) && MessageBox.Show(this,
            "¿Descartar estas rondas del asistente? Los archivos del registro general no se borran.",
            "Reiniciar diagnóstico",MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
        Detach(); Array.Clear(runs,0,runs.Length);step=0;initialSlot=-1;correction=null;Render();
    }
    private void Render(){UpdateButtons();OutputRefresh();}
    private void OutputRefresh()
    {
        var s=new StringBuilder();
        s.AppendLine("Conexión indicada por el usuario; los datos no miden el tiempo de botón a pantalla.");
        for(int i=0;i<step;i++)
        {
            var r=runs[i];
            s.AppendLine().AppendLine(Stage(i)+": "+r.Seconds+" s · "+r.Marks+" tirones marcados");
            s.AppendLine(r.Describe());
            if(!ConnectionEvidence.Valid(r)) s.AppendLine("Muestra no comparable: cobertura insuficiente o pausas del monitor.");
        }
        if(step>=3)
        {
            int decision=ConnectionEvidence.Compare(runs[0],runs[1],runs[2]);
            s.AppendLine();
            s.AppendLine(decision==1 ? "El fallo se repitió por Bluetooth, no por USB. Puedes jugar por cable mientras verificas un cambio en Bluetooth." :
                decision==2 ? "El fallo también aparece por USB. No cambies Bluetooth: prueba salto con teclado en el mismo entrenamiento. Si ambos fallan, revisa también el juego o el PC." :
                decision==3 ? "El problema aparece por USB. Prueba otro cable de datos o puerto antes de cambiar el mando." :
                "Prueba inconclusa: no se reprodujo de forma comparable o hubo pausas del PC. Repite con más duración cuando vuelva el tirón.");
        }
        if(correction!=null)s.AppendLine("Cambio registrado: "+correction);
        if(step==5)s.AppendLine().AppendLine(ConnectionEvidence.ImproveLabel(runs[0],runs[2],runs[3],runs[4]));
        output.Text=s.ToString();
    }
    private void Probe()
    {
        if(probing)return;
        probing=true; ble.Text="Consultando a Windows...";
        ThreadPool.QueueUserWorkItem(delegate
        {
            string read=BleReadout.Probe();
            try {
                if(!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate {probing=false;ble.Text=bleText=read;});
            } catch(InvalidOperationException) {}
        });
    }
}

