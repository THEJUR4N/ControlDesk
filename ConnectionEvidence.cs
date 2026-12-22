using System;
using System.Text;

internal static class ConnectionEvidence
{
    internal static bool Valid(TrialResult r)
    {
        return r != null && r.Reads >= r.Seconds*5 && r.Unavailable*2 < r.Reads &&
            r.Scheduler <= Math.Max(3,r.Seconds/15);
    }
    static bool Objective(TrialResult r) { return r.Drops>0 || r.Stalls>=2; }
    static bool Feeling(TrialResult r) { return r.Marks>=2; }
    static bool Symptoms(TrialResult r) { return Objective(r) || Feeling(r); }
    internal static int Compare(TrialResult a, TrialResult usb, TrialResult b)
    {
        if (!Valid(a) || !Valid(usb) || !Valid(b) || a.Seconds!=usb.Seconds || a.Seconds!=b.Seconds) return 0;
        if ((Objective(a) && Objective(b) || Feeling(a) && Feeling(b)) &&
            !Objective(usb) && usb.Marks==0 && usb.Unavailable==0) return 1;
        if (Symptoms(a) && Symptoms(usb) && Symptoms(b)) return 2;
        if (Symptoms(usb) && !Symptoms(a) && !Symptoms(b)) return 3;
        return 0;
    }
    internal static bool Improved(TrialResult a,TrialResult b,TrialResult after1,TrialResult after2)
    {
        if (!Valid(a) || !Valid(b) || !Valid(after1) || !Valid(after2) ||
            a.Seconds!=b.Seconds || a.Seconds!=after1.Seconds || a.Seconds!=after2.Seconds) return false;
        if (after1.Drops>0 || after2.Drops>0 || after1.Stalls>1 || after2.Stalls>1 ||
            after1.Unavailable>0 || after2.Unavailable>0) return false;
        // Evaluate the same outcome in both repetitions; don't mix felt vs measured faults.
        bool felt = Feeling(a) && Feeling(b) && Math.Max(after1.Marks,after2.Marks)*2<=Math.Min(a.Marks,b.Marks);
        bool measured = Objective(a) && Objective(b) && after1.Stalls==0 && after2.Stalls==0 &&
            after1.Marks<=a.Marks && after2.Marks<=b.Marks;
        return felt || measured;
    }
    internal static string ImproveLabel(TrialResult a, TrialResult b, TrialResult x, TrialResult y)
    {
        if (!Improved(a,b,x,y)) return "No se comprobó una mejora repetible. No cambies otra opción hasta completar una comparación válida.";
        if (Feeling(a) && Feeling(b) && Math.Max(x.Marks,y.Marks)*2<=Math.Min(a.Marks,b.Marks))
            return "MEJORA COMPROBADA EN LA PRUEBA: bajaron los tirones que marcaste en ambas repeticiones. No es una medición de latencia.";
        return "MEJORA COMPROBADA EN EL REGISTRO: no se repitieron los cortes o bloqueos de XInput en ambas pruebas. No es una medición de latencia.";
    }
    internal static string Describe()
    {
        return "Mismo mando, misma ranura y mismo entrenamiento libre en Rocket League. No cambies FPS, pantalla ni otros ajustes. Juega y marca cada tirón con Ctrl+Alt+F10. Conserva la misma duración para las cinco mediciones.";
    }
    internal static bool SelfTest()
    {
        var poor=new TrialResult(1000,9,3,2,1,0,800,300,4,60);
        var good=new TrialResult(1000,0,0,0,0,0,250,.5,0,60);
        var busy=new TrialResult(1000,0,0,0,0,8,250,.5,0,60);
        var wrongDuration=new TrialResult(1000,0,0,0,0,0,250,.5,0,120);
        var marks=new TrialResult(1000,0,0,0,0,0,250,.5,3,60);
        var mild=new TrialResult(1000,0,0,0,0,0,250,.5,1,60);
        var bothBad=new TrialResult(1000,0,0,3,0,0,250,.5,1,60);
        return Compare(poor,good,poor)==1 && Compare(poor,poor,poor)==2 &&
            Compare(good,poor,good)==3 && Compare(good,good,good)==0 &&
            Compare(poor,wrongDuration,poor)==0 && Compare(poor,busy,poor)==0 &&
            Compare(poor,good,good)==0 && Compare(marks,good,marks)==1 &&
            Improved(poor,poor,good,good) && Improved(marks,marks,mild,mild) &&
            !Improved(good,good,good,good) && !Improved(marks,marks,good,marks) &&
            !Improved(poor,poor,good,bothBad) && !Improved(poor,poor,good,wrongDuration);
    }
}
