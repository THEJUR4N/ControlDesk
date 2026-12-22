using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

internal static class BleReadout
{
    internal static string Decode(string output)
    {
        var v=output.Trim().Split('|');
        int interval, skip, timeout;
        if((v.Length==4 || v.Length==5) && v[0]=="OK" && int.TryParse(v[1],out interval) && interval>=6 && interval<=3200 &&
            int.TryParse(v[2],out skip) && skip>=0 && skip<=499 &&
            int.TryParse(v[3],out timeout) && timeout>=10 && timeout<=3200)
        {
            string name="Mando Xbox";
            if(v.Length==5 && v[4].Length<=300)
                try {
                    string n=Encoding.UTF8.GetString(Convert.FromBase64String(v[4])).Replace("\r"," ").Replace("\n"," ").Trim();
                    if(n.Length>0)name=n;
                }catch(FormatException){}
            return name+" · "+string.Format(CultureInfo.CurrentCulture,
                "Bluetooth LE: intervalo negociado {0:0.00} ms; el mando puede omitir hasta {1} eventos; tiempo de supervisión {2} ms. No es latencia del botón ni identifica la ranura XInput.",
                interval*1.25,skip,timeout*10);
        }
        if(v.Length==2 && v[0]=="NONE") return "No se encontró un mando Xbox emparejado y conectado por Bluetooth LE. Puede estar apagado, por USB o usar otro transporte.";
        if(v.Length==2 && v[0]=="AMBIGUOUS") return "Hay varios mandos Xbox BLE. Deja conectado solo el que quieres comprobar.";
        return "Windows no informó parámetros BLE válidos. Puedes continuar con Bluetooth–USB–Bluetooth.";
    }
    internal static string Probe()
    {
        try
        {
            string script;
            using (var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("ControlDesk.BleProbe"))
            using (var r=new StreamReader(s,Encoding.UTF8)) script=r.ReadToEnd();
            var ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            string args="-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var i=new ProcessStartInfo(ps,args) {UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8};
            using(var p=Process.Start(i))
            {
                if(!p.WaitForExit(9500)) { try {p.Kill();} catch(InvalidOperationException){} return "Windows no respondió a tiempo. No se cambió el enlace."; }
                return p.ExitCode==0 ? Decode(p.StandardOutput.ReadToEnd()) : Decode("");
            }
        }
        catch { return "No se pudo consultar Bluetooth LE. No se cambió el enlace."; }
    }
    internal static bool SelfTest()
    {
        string valid=Decode("OK|12|0|100");
        return valid.Contains("Bluetooth LE: intervalo negociado 15") && !Decode("OK|0|0|0").Contains("negociado") &&
            Decode("NONE|placeholder").Contains("No se encontró") && Decode("AMBIGUOUS|placeholder").Contains("varios");
    }
}
