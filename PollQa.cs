using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

internal static class PollQa
{
    private static PollTransition Record(PollRecovery r, int t, double api = .25, bool available = true, double jitter = .1, bool native = true, bool precise = false)
    {
        return r.Record(t,api,available,jitter,native,precise);
    }

    public static int Validate()
    {
        if (PollClock.Due(10,11,10,false)!=20 || PollClock.Due(10,18,10,false)!=28 ||
            PollClock.Due(10,32,10,true)!=42) return 24;

        var r = new PollRecovery();
        if (Record(r,100,80)!=PollTransition.Started || r.Delay(false)!=10) return 25;
        for (int j=0;j<4;j++) if (Record(r,120+j*38)!=PollTransition.None) return 26;
        if (Record(r,272)!=PollTransition.Restored || r.Recovering) return 27;

        r = new PollRecovery();
        Record(r,90);
        if (Record(r,120,25)!=PollTransition.Started || Record(r,180)!=PollTransition.None ||
            Record(r,260,28)!=PollTransition.Adjusted || r.Delay(false)!=24) return 28;
        for (int j=0;j<4;j++) Record(r,300+j*37);
        if (Record(r,451)!=PollTransition.Calibrated || r.Recovering) return 29;
        if (Record(r,2510)!=PollTransition.FastProbe || r.Delay(false)!=10) return 30;
        if (Record(r,2530,45)!=PollTransition.ProbeFailed || r.Delay(false)!=24) return 31;
        for (int j=0;j<4;j++) Record(r,2550+j*38);
        if (Record(r,2702)!=PollTransition.Calibrated || Record(r,5000)!=PollTransition.None) return 32;
        if (Record(r,10532)!=PollTransition.FastProbe || r.Delay(false)!=10) return 33;

        r = new PollRecovery();
        Record(r,100);
        if (Record(r,150,.25,true,25)!=PollTransition.Started ||
            Record(r,210,.25,true,21)!=PollTransition.Adjusted || !r.PreciseForJitter || r.Delay(true)!=32) return 34;
        for (int j=0;j<4;j++) if (Record(r,230+j*38,.25,true,.9,true,true)!=PollTransition.None) return 35;
        if (Record(r,382,.25,true,.9,true,true)!=PollTransition.Calibrated || r.WorstJitter!=.9) return 36;

        r = new PollRecovery();
        Record(r,100);
        Record(r,150,.25,true,25);
        Record(r,210,.25,true,21);
        for (int j=0;j<4;j++) Record(r,230+j*38,.25,true,.9,false,false);
        if (Record(r,382,.25,true,.9,false,false)!=PollTransition.Restored || r.PreciseForJitter) return 37;
        Record(r,460,30);
        if (Record(r,500,.5,false)!=PollTransition.Lost) return 38;
        for (int j=0;j<8;j++) Record(r,600+j*1000,.5,false);
        if (r.Delay(true)!=1000 || Record(r,9000)!=PollTransition.None || r.Delay(false)!=10) return 39;
        r = new PollRecovery();
        Record(r,100,25);
        Record(r,145,25);
        Record(r,200,25);
        Record(r,255,25);
        Record(r,315,25);
        Record(r,375,25);
        if (r.Delay(false)!=65 || Record(r,950,25)!=PollTransition.StillSlow || !r.Recovering) return 40;

        using (var stop = new ManualResetEvent(true))
        using (var clock = new PollClock(stop))
        {
            var watch = Stopwatch.StartNew();
            clock.Wait(1000, true);
            if (watch.ElapsedMilliseconds >= 750) return 41;
        }
        return 0;
    }

    public static void Benchmark(string file)
    {
        var s = new StringBuilder("Intervalo (ms);Reloj;Muestras;Espera mediana (ms);Atraso p95 (ms)\r\n");
        using (var stop = new ManualResetEvent(false))
        using (var clock = new PollClock(stop))
        {
            foreach (int d in new int[]{10,32})
            for (int turn=0;turn<4;turn++)
            {
                bool precise=turn%2==1;
                double[] waits=new double[60];
                var watch=Stopwatch.StartNew();
                for (int j=0;j<waits.Length;j++)
                {
                    double start=watch.Elapsed.TotalMilliseconds;
                    clock.Wait(d,precise);
                    waits[j]=watch.Elapsed.TotalMilliseconds-start;
                }
                Array.Sort(waits);
                s.AppendFormat(CultureInfo.InvariantCulture,"{0};{1};{2};{3:F2};{4:F2}\r\n",
                    d,clock.Mode(precise),waits.Length,waits[29],Math.Max(0,waits[56]-d));
            }
        }
        File.WriteAllText(file,s.ToString(),Encoding.UTF8);
    }
}
