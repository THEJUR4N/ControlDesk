using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace ControlDeskAppearance {
    // Original geometric ring, with a travelling pulse. No third-party logo.
    internal static class PulseRing {
        internal static double Field(double x, double y) {
            return Math.Min(1, Math.Abs(Math.Sqrt(x*x+y*y)-.65)/.12);
        }
        internal static void DrawOutline(Graphics g, Pen pen, float radius) {
            if(radius<=0)return;
            float r=.65f*radius;
            g.DrawEllipse(pen,-r,-r,r*2,r*2);
        }
        internal static void Draw(Graphics g,int width,int height,Theme theme,double tick,bool header) {
            if(width<2||height<2)return;
            var state=g.Save();
            try {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(width*.5f,height*.5f);
                float r=Math.Min(width,height)*.36f;
                using(var ring=new Pen(Color.FromArgb(100,theme.Accent),Math.Max(1,r*.08f)))
                using(var pulse=new Pen(Color.FromArgb(220,theme.Accent),Math.Max(1,r*.12f))) {
                    pulse.StartCap=LineCap.Round;pulse.EndCap=LineCap.Round;
                    g.DrawEllipse(ring,-r,-r,r*2,r*2);
                    g.DrawArc(pulse,-r,-r,r*2,r*2,(float)(tick*35%360),65);
                }
            } finally {g.Restore(state);}
        }
    }
}
