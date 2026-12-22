using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using ControlDeskAppearance;

internal static class TableFrameQa
{
    internal static int Run()
    {
        using(var frame=new Bitmap(53,40))
        using(var destination=new Bitmap(20,15))
        {
            for(int y=0;y<frame.Height;y++)for(int x=0;x<frame.Width;x++)
                frame.SetPixel(x,y,Color.FromArgb(x*3,y*6,((x+y)&1)*235));
            using(var g=Graphics.FromImage(destination))AppearanceController.BlitAligned(frame,g,new Rectangle(10,6,20,15),Point.Empty);
            for(int y=0;y<15;y++)for(int x=0;x<20;x++)
                if(frame.GetPixel(x+10,y+6).ToArgb()!=destination.GetPixel(x,y).ToArgb())return 21;
        }
        Application.EnableVisualStyles();
        using(var host=new Form{ClientSize=new Size(800,500)})
        using(var surface=new AnimationSurface{Dock=DockStyle.Fill,ColumnCount=1})
        using(var table=new AnimationList{Dock=DockStyle.Fill,View=View.Details})
        {
            table.Columns.Add("Proceso",300);table.Columns.Add("RAM",180);
            host.Controls.Add(surface);surface.Controls.Add(table);
            int exit=22;
            host.Shown+=delegate{host.BeginInvoke((MethodInvoker)delegate{
                using(var ctl=new AppearanceController(host,surface)){
                    var f=typeof(AppearanceController).GetField("theme",BindingFlags.NonPublic|BindingFlags.Instance);
                    var apply=typeof(AppearanceController).GetMethod("Apply",BindingFlags.NonPublic|BindingFlags.Instance);
                    var render=typeof(AppearanceController).GetMethod("Render",BindingFlags.NonPublic|BindingFlags.Instance);
                    var theme=(Theme)f.GetValue(ctl);theme.Whole=true;theme.Motion=false;theme.Effect=20;theme.Opacity=0;
                    apply.Invoke(ctl,null);
                    table.Update();
                    bool aligned=surface.Frame!=null&&surface.Frame.Size==surface.ClientSize;
                    bool every=true;int invalidations=0;
                    table.Invalidated+=delegate(object o,InvalidateEventArgs a){if(a.InvalidRect.Height>0)invalidations++;};
                    var trace=new System.Collections.Generic.List<string>();
                    for(int j=0;j<6;j++){
                        if(j==3){table.Items.Add(new ListViewItem(new[]{"Caso con fila","1 MiB"}));table.Update();}
                        int paints=table.BodyPaints,frames=ctl.FrameCount,invalidated=invalidations;
                        render.Invoke(ctl,null);
                        table.Update();
                        using(var captured=new Bitmap(table.Width,table.Height))
                            table.DrawToBitmap(captured,table.ClientRectangle);
                        trace.Add(j+": "+frames+" -> "+ctl.FrameCount+", paint="+paints+" -> "+table.BodyPaints+
                            ", invalid="+invalidated+" -> "+invalidations+", body="+table.BodyBounds);
                        if(ctl.FrameCount!=frames+1 || invalidations<=invalidated || table.BodyPaints<=paints)every=false;
                    }
                    if(aligned&&every)exit=0;
                    trace.Add("Aligned="+aligned+"; every="+every+"; table="+table.ClientSize+"; frame="+surface.Frame.Size);
                    System.IO.File.WriteAllLines(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QA-tabla-frames.txt"),trace);
                }
                host.Close();
            });};
            host.ShowDialog();return exit;
        }
    }
}
