using System;
using System.Diagnostics;
using System.Globalization;

internal sealed class PadObservation
{
    internal readonly Native.Pad Pad;
    internal readonly long Stamp;
    internal PadObservation(Native.Pad p, long stamp) { Pad=p; Stamp=stamp; }
}

internal sealed class LinkTrial
{
    private readonly object gate=new object();
    private readonly long deadline;
    private readonly int seconds;
    private int marks;
    private long lastMark = -1;
    private int reads, slow, unavailable, stalls, drops, scheduler;
    private bool? previousConnected;
    private double total, worst;
    internal LinkTrial(int seconds) { this.seconds=seconds; deadline=Stopwatch.GetTimestamp()+seconds*Stopwatch.Frequency; }
    internal void Mark()
    {
        lock(gate)
        {
            long now=Stopwatch.GetTimestamp();
            if(now<deadline && (lastMark<0 || now-lastMark>=Stopwatch.Frequency)) { marks++;lastMark=now; }
        }
    }
    internal int SecondsLeft { get { return Math.Max(0,(int)Math.Ceiling((deadline-Stopwatch.GetTimestamp())/(double)Stopwatch.Frequency)); } }
    internal void Record(double ms, bool connected, bool delayedThread)
    {
        lock(gate)
        {
            if (Stopwatch.GetTimestamp()>=deadline) return;
            ++reads;
            if (ms>=20) ++slow;
            if (ms>=180) ++stalls;
            if (delayedThread) ++scheduler;
            if (!connected) ++unavailable;
            if (previousConnected==true && !connected) ++drops;
            previousConnected=connected;
            total+=ms;worst=Math.Max(worst,ms);
        }
    }
    internal TrialResult Read()
    {
        lock(gate) return new TrialResult(reads,slow,unavailable,stalls,drops,scheduler,total,worst,marks,seconds);
    }
}

internal sealed class TrialResult
{
    internal readonly int Reads, Slow, Unavailable, Stalls, Drops, Scheduler, Marks, Seconds;
    internal readonly double TotalMs, WorstMs;
    internal TrialResult(int reads,int slow,int unavailable,int stalls,int drops,int scheduler,double total,double worst,int marks=0,int seconds=30)
    { Reads=reads;Slow=slow;Unavailable=unavailable;Stalls=stalls;Drops=drops;Scheduler=scheduler;TotalMs=total;WorstMs=worst;Marks=marks;Seconds=seconds; }
    internal double Rate(int count) { return Reads==0 ? 0 : 100.0*count/Reads; }
    internal string Describe()
    {
        return String.Format(CultureInfo.CurrentCulture,
            "{0} lecturas; {1} sin respuesta ({2:0.0}%); {3} lentas ({4:0.0}%); {5} de ≥180 ms; {6} desconexiones; {7} pausas del monitor. Media {8:0.0} ms, máxima {9:0.0} ms.",
            Reads,Unavailable,Rate(Unavailable),Slow,Rate(Slow),Stalls,Drops,Scheduler,Reads==0?0:TotalMs/Reads,WorstMs);
    }
    internal static string Compare(TrialResult bt, TrialResult usb)
    {
        if (bt==null || usb==null || bt.Reads<35 || usb.Reads<35) return "Completa las dos pruebas con el mismo mando, puerto/ranura y juego.";
        if (bt.Unavailable>=bt.Reads/2 || usb.Unavailable>=usb.Reads/2)
            return "Faltó el mando en buena parte de la prueba. Comprueba la ranura y repite; no hay una comparación válida.";
        if (bt.Scheduler>=3 || usb.Scheduler>=3) return "Hubo pausas del monitor. Repite ambas pruebas en condiciones comparables antes de culpar al enlace.";
        double b=bt.Rate(bt.Slow), u=usb.Rate(usb.Slow);
        if ((bt.Drops>=1 && usb.Drops==0 && usb.Unavailable==0) ||
            (bt.Stalls>=2 && usb.Stalls==0 && usb.Unavailable==0) ||
            (bt.Slow>=5 && b>=u+1.0 && b>=u*1.7 && usb.Drops==0 && usb.Unavailable==0))
            return "USB fue más estable en estas dos pruebas. Úsalo para jugar y revisa Bluetooth después, sin cambiar la calibración.";
        if ((usb.Drops>=1 && bt.Drops==0 && bt.Unavailable==0) ||
            (usb.Stalls>=2 && bt.Stalls==0 && bt.Unavailable==0) ||
            (usb.Slow>=5 && u>=b+1.0 && u>=b*1.7 && bt.Drops==0 && bt.Unavailable==0))
            return "Bluetooth salió mejor en esta comparación. Comprueba que el cable sea de datos y prueba otro puerto antes de cambiar ajustes.";
        if (bt.Stalls+usb.Stalls>=2 || bt.Drops+usb.Drops>=2)
            return "Los problemas no quedan aislados a un solo enlace. Repite con el mismo juego y cable de datos; no calibres para corregir latencia.";
        return "No hubo una diferencia clara. Si el tirón es intermitente, repite cuando aparezca y marca el momento en el registro.";
    }
}

internal sealed class StickStudy
{
    private readonly double[] sum=new double[4];
    private readonly int[] min={32767,32767,32767,32767},max={-32768,-32768,-32768,-32768};
    private int centerCount,rangeCount;
    private double leftDrift,rightDrift;
    internal bool HasCenter { get { return centerCount>=15; } }
    internal bool HasRange { get { return rangeCount>=40; } }
    internal void Center(Native.Pad p)
    {
        ++centerCount;
        sum[0]+=p.lx;sum[1]+=p.ly;sum[2]+=p.rx;sum[3]+=p.ry;
        leftDrift=Math.Max(leftDrift,Radius(p.lx,p.ly));
        rightDrift=Math.Max(rightDrift,Radius(p.rx,p.ry));
    }
    internal void Range(Native.Pad p)
    {
        ++rangeCount;
        Adjust(0,p.lx);Adjust(1,p.ly);Adjust(2,p.rx);Adjust(3,p.ry);
    }
    private void Adjust(int i,int x) { min[i]=Math.Min(min[i],x); max[i]=Math.Max(max[i],x); }
    private static double Radius(double x,double y) { return Math.Sqrt(x*x+y*y)/32767.0; }
    internal double Suggested { get { return Math.Max(.03,Math.Ceiling((Math.Max(leftDrift,rightDrift)+.015)*100.0)/100.0); } }
    internal PointFloat Preview(int index,int x,int y)
    {
        return new PointFloat(Normalize(index,x),Normalize(index+1,y));
    }
    private double Normalize(int i,int raw)
    {
        double c=HasCenter?sum[i]/centerCount:0;
        double side=HasRange ? (raw>=c ? max[i]-c : c-min[i]) : 32767;
        return Math.Max(-1,Math.Min(1,(raw-c)/Math.Max(8000,side)));
    }
    internal string Report()
    {
        if (!HasCenter) return "Deja ambos sticks quietos durante la prueba de centro. Sin suficientes muestras no se recomienda una zona muerta.";
        string row="Reposo máx. — izquierdo "+leftDrift.ToString("P1")+", derecho "+rightDrift.ToString("P1")+".";
        if (Suggested>.18) row+=" Desvío alto: repite sin tocar los sticks; si persiste, usa Accesorios de Xbox o revisa desgaste.";
        else row+=" Punto de partida para la zona muerta de Rocket League: "+Suggested.ToString("0.00",CultureInfo.InvariantCulture)+". Ajusta en el juego; esta app no remapea el mando.";
        if (HasRange)
        {
            row+=Environment.NewLine+"Alcance Lx/Ly/Rx/Ry (mín. a máx.): ";
            for(int i=0;i<4;i++) row+=(i==0?"":" · ")+min[i]+" a "+max[i];
            for(int i=0;i<4;i++) if(max[i]<24000 || min[i]>-24000) {
                row+=Environment.NewLine+"Algún eje no llegó al 73%. Empuja cada stick arriba, abajo, izquierda y derecha hasta el tope y repite.";break;
            }
        }
        return row;
    }
}
internal struct PointFloat
{
    internal readonly double X,Y;
    internal PointFloat(double x,double y) {X=x;Y=y;}
}
