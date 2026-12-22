using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal sealed class KeyboardCheck : Form
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RawDevice { public ushort Page, Usage;public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Header { public uint Type, Size;public IntPtr Device, WParam; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceEntry { public IntPtr Handle;public uint Kind; }
    [DllImport("user32.dll")]
    private static extern uint GetRawInputDeviceList(IntPtr list,ref uint count,uint elementSize);
    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceProperty {public Guid Fmtid;public uint Pid; }
    [DllImport("user32.dll",SetLastError=true)]
    private static extern bool RegisterRawInputDevices(RawDevice[] list,uint count,uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(IntPtr input,uint command,IntPtr data,ref uint length,uint headerSize);
    [DllImport("user32.dll",EntryPoint="GetRawInputDeviceInfoW",CharSet=CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device,uint command,StringBuilder value,ref uint length);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,EntryPoint="CM_Locate_DevNodeW")]
    private static extern uint Locate(out uint node,string instance,uint flags);
    [DllImport("cfgmgr32.dll",EntryPoint="CM_Get_Parent")]
    private static extern uint GetParentNode(out uint parent,uint node,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,EntryPoint="CM_Get_Device_IDW")]
    private static extern uint GetInstance(uint node,StringBuilder id,int capacity,uint flags);
    [DllImport("cfgmgr32.dll",EntryPoint="CM_Get_DevNode_Registry_PropertyW",CharSet=CharSet.Unicode)]
    private static extern uint GetLabel(uint node,uint property,out uint type,byte[] data,ref uint length,uint flags);
    [DllImport("cfgmgr32.dll",EntryPoint="CM_Get_DevNode_PropertyW")]
    private static extern uint GetDevProperty(uint node,ref DeviceProperty key,out uint type,byte[] data,ref uint length,uint flags);

    private sealed class KeyboardDevice
    {
        public string Name,Transport;
        public int Releases;
        public bool CompositeMouse;
    }
    private readonly Dictionary<IntPtr,KeyboardDevice> devices=new Dictionary<IntPtr,KeyboardDevice>();
    private readonly Label status = new Label();
    private readonly TextBox result = new TextBox();
    private readonly Button start = new ControlDeskAppearance.MotionButton();
    private readonly Timer timer = new Timer();
    private readonly uint headerSize=(uint)Marshal.SizeOf(typeof(Header));
    private IntPtr packet;
    private bool enabled, dirty;
    private int total;

    internal KeyboardCheck()
    {
        Text="ControlDesk · Teclados inalámbricos / USB";Size=new Size(710,390);MinimumSize=new Size(615,320);
        StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10F);
        var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(14)};
        for(int i=0;i<3;i++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(layout);
        var help=new Label{Text="Pulsa Iniciar y suelta varias veces una tecla en cada teclado. Solo se cuenta que hubo actividad. No se guarda la tecla, texto ni registro en disco.",AutoSize=true,MaximumSize=new Size(545,0)};
        layout.Controls.Add(help,0,0);
        start.Text="Iniciar prueba";start.AutoSize=true;start.Click+=delegate {if(enabled)Stop();else BeginTest();};
        layout.Controls.Add(start,0,1);
        status.AutoSize=true;layout.Controls.Add(status,0,2);
        result.ReadOnly=true;result.Multiline=true;result.ScrollBars=ScrollBars.Vertical;result.Dock=DockStyle.Fill;
        layout.Controls.Add(result,0,3);
        timer.Interval=200;timer.Tick+=delegate {if(dirty)RefreshResult();};
        Shown+=delegate {FindKeyboards();RefreshResult();timer.Start();status.Text="Esperando que inicies la prueba.";};
        FormClosed+=delegate {Stop();timer.Stop();timer.Dispose();if(packet!=IntPtr.Zero){Marshal.FreeHGlobal(packet);packet=IntPtr.Zero;}};
    }
    private void FindKeyboards()
    {
        uint count=0, elementSize=(uint)Marshal.SizeOf(typeof(DeviceEntry));
        if(GetRawInputDeviceList(IntPtr.Zero,ref count,elementSize)==uint.MaxValue || count==0 || count>512)return;
        var list=Marshal.AllocHGlobal((int)(count*elementSize));
        try
        {
            uint read=GetRawInputDeviceList(list,ref count,elementSize);
            if(read==uint.MaxValue)return;
            for(int i=0;i<read && devices.Count<32;i++)
            {
                var d=(DeviceEntry)Marshal.PtrToStructure(IntPtr.Add(list,(int)(i*elementSize)),typeof(DeviceEntry));
                if(d.Kind==1 && !devices.ContainsKey(d.Handle))
                {
                    var device=Describe(d.Handle);
                    if(!device.CompositeMouse)devices.Add(d.Handle,device);
                }
            }
        } finally { Marshal.FreeHGlobal(list); }
    }
    internal static bool Probe(string file)
    {
        using(var form=new KeyboardCheck())
        {
            // Test enumeration and registration, without processing or synthesizing keys.
            form.BeginTest();
            bool ok=form.enabled;
            form.Stop();
            System.IO.File.WriteAllText(file,"Registro Raw Input: "+ok+Environment.NewLine+form.result.Text,Encoding.UTF8);
            if(form.packet!=IntPtr.Zero){Marshal.FreeHGlobal(form.packet);form.packet=IntPtr.Zero;}
            form.timer.Dispose();
            return ok;
        }
    }
    private void BeginTest()
    {
        if(packet==IntPtr.Zero)packet=Marshal.AllocHGlobal(512);
        devices.Clear();total=0;FindKeyboards();
        enabled=RegisterRawInputDevices(new[]{new RawDevice{Page=1,Usage=6,Flags=0x100,Target=Handle}},1,(uint)Marshal.SizeOf(typeof(RawDevice)));
        start.Text=enabled ? "Detener prueba" : "Iniciar prueba";
        status.Text=enabled ? "Prueba activa. Suelta la tecla para sumar una pulsación." : "Windows no permitió iniciar la prueba.";
        RefreshResult();
    }
    private void Stop()
    {
        if(enabled)RegisterRawInputDevices(new[]{new RawDevice{Page=1,Usage=6,Flags=1,Target=IntPtr.Zero}},1,(uint)Marshal.SizeOf(typeof(RawDevice)));
        enabled=false;start.Text="Iniciar prueba";status.Text="Prueba detenida.";
        RefreshResult();
    }
    private void RefreshResult()
    {
        dirty=false;
        var s=new StringBuilder();
        s.AppendLine("Soltadas detectadas: "+total+". No equivale a latencia ni cuenta teclas sostenidas.");
        foreach(var d in devices.Values) s.AppendLine("• "+d.Name+" · "+d.Transport+" · "+d.Releases+" soltadas");
        result.Text=s.ToString();
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0xFF && enabled && packet!=IntPtr.Zero)
        {
            uint size=512;
            uint read=GetRawInputData(m.LParam,0x10000003,packet,ref size,headerSize);
            if(read>=headerSize+16 && read<=512)
            {
                Header h=(Header)Marshal.PtrToStructure(packet,typeof(Header));
                // RAWKEYBOARD.Flags is at offset 2. Do not read VKey or scan code.
                if(h.Type==1 && (Marshal.ReadInt16(packet,(int)headerSize+2)&1)!=0)
                {
                    KeyboardDevice d;
                    if(!devices.TryGetValue(h.Device,out d))
                    {
                        if(devices.Count>=32) {base.WndProc(ref m);return;}
                        devices[h.Device]=d=Describe(h.Device);
                    }
                    d.Releases++;total++;dirty=true;
                }
            }
        }
        base.WndProc(ref m);
    }
    private static string Trim(byte[] value,uint size)
    {
        return Encoding.Unicode.GetString(value,0,(int)Math.Min(size,(uint)value.Length)&~1).TrimEnd('\0').Trim();
    }
    private static string Nice(string s)
    {
        if(String.IsNullOrWhiteSpace(s) || s.StartsWith("@") || s.Length>160)return null;
        return s.Replace("\r"," ").Replace("\n"," ");
    }
    private static bool Generic(string s)
    {
        if(s==null)return true;
        string n=s.ToLowerInvariant();
        return n.Contains("hid keyboard") || n.Contains("teclado compatible") ||
            n.Contains("input device") || n.Contains("dispositivo de entrada") || n.Contains("generic") ||
            n.Contains("composite") || n.Contains("enumerator") || n.Contains("root hub") ||
            n.Contains("controller") || n.Contains("controlador") || n.Contains("enumerador") ||
            n.Contains("receiver") || n.Contains("receptor") ||
            n.Contains("puente") || n.Contains("bridge") || n.Contains("chipset") ||
            n=="keyboard" || n=="teclado";
    }
    private static KeyboardDevice Describe(IntPtr handle)
    {
        var k=new KeyboardDevice {Name="Teclado (modelo no informado)",Transport="transporte no identificado"};
        try
        {
            uint size=1024;
            var builder=new StringBuilder((int)size);
            uint rc=GetRawInputDeviceInfo(handle,0x20000007,builder,ref size);
            if(rc==uint.MaxValue)return k;
            string path=builder.ToString();
            if(path.StartsWith(@"\\?\"))path=path.Substring(4);
            string[] chunks=path.Split('#');
            string instance=chunks.Length>=3?string.Join("\\",chunks,0,3):path;
            uint node;
            bool isBt=false,isUsb=false,isInternal=false,identified=false;
            if(Locate(out node,instance,0)==0)
            for(int depth=0;depth<6;depth++)
            {
                var id=new StringBuilder(400);
                if(GetInstance(node,id,id.Capacity,0)==0)
                {
                    string v=id.ToString().ToUpperInvariant();
                    if(v.StartsWith("PCI\\") || v.StartsWith("ROOT\\") || (!v.Contains("PNP0303") && v.StartsWith("ACPI\\PNP0A"))) break;
                    if(v.StartsWith("BTHLE") || v.StartsWith("BTHENUM") || v.StartsWith("BTH\\")) isBt=true;
                    if(v.StartsWith("USB\\")) isUsb=true;
                    if(v.StartsWith("ACPI\\") || v.Contains("PNP0303")) isInternal=true;
                }
                var property=new DeviceProperty {Fmtid=new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"),Pid=4};
                var bytes=new byte[320];uint len=(uint)bytes.Length, type;
                string label=GetDevProperty(node,ref property,out type,bytes,ref len,0)==0 && type==18 ? Nice(Trim(bytes,len)):null;
                if(Generic(label))
                {
                    len=(uint)bytes.Length;
                    label=GetLabel(node,13,out type,bytes,ref len,0)==0 && type==1 ? Nice(Trim(bytes,len)):null;
                }
                // Exclude USB host and radio names; only report a non-generic device name.
                if(!identified && !Generic(label) && (depth<=3 || isBt))
                {
                    k.Name=label;identified=true;
                }
                uint parent;
                if(GetParentNode(out parent,node,0)!=0)break;
                node=parent;
            }
            string display=k.Name.ToLowerInvariant();
            if(display.Contains("mouse") || display.Contains("ratón"))
            {
                k.CompositeMouse=true;
                k.Name+=" (interfaz de teclas)";
            }
            k.Transport=isBt?"Bluetooth (inalámbrico)":isUsb ?
                (display.Contains("wireless") || display.Contains("inalámbrico")?"USB, posible receptor inalámbrico":"USB: cable o receptor no distinguible") :
                isInternal?"interno / ACPI":"transporte no identificado";
        }catch(Exception){}
        return k;
    }
}

