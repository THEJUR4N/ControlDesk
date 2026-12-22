using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

internal sealed class AnimationSurface : TableLayoutPanel
{
    internal Bitmap Frame;
    internal AnimationSurface()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var frame=Frame;
        if(frame==null)base.OnPaintBackground(e);
        else if(frame.Size==ClientSize)e.Graphics.DrawImageUnscaled(frame,0,0);
        else
        {
            var state=e.Graphics.Save();
            try
            {
                e.Graphics.InterpolationMode=InterpolationMode.Bilinear;
                e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
                using(var edge=new ImageAttributes())
                {
                    edge.SetWrapMode(WrapMode.TileFlipXY);
                    var clip=Rectangle.Intersect(ClientRectangle,e.ClipRectangle);
                    if(clip.Width<1||clip.Height<1)return;
                    float sx=(float)frame.Width/ClientSize.Width,sy=(float)frame.Height/ClientSize.Height;
                    e.Graphics.DrawImage(frame,clip,clip.X*sx,clip.Y*sy,clip.Width*sx,clip.Height*sy,GraphicsUnit.Pixel,edge);
                }
            }
            finally {e.Graphics.Restore(state);}
        }
    }
}
internal sealed class AnimationRow : FlowLayoutPanel
{
    internal Color Tint;
    internal AnimationRow()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if(Tint.A!=0)using(var brush=new SolidBrush(Tint))e.Graphics.FillRectangle(brush,e.ClipRectangle);
    }
}
internal sealed class AnimationList : ListView
{
    private const int ReflectedNotify=0x204e, CustomDraw=-12;
    private const int PrePaint=1, PostPaint=2, NotifyPostPaint=0x10, GetListHeader=0x101f;
    internal Action<AnimationList,Graphics,Rectangle> DrawBody;
    internal int BodyPaints {get;private set;}
    internal AnimationList() { DoubleBuffered=true; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Notice { internal IntPtr Window, Id; internal int Code; }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { internal int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PaintNotice { internal Notice Header; internal int Stage; internal IntPtr Dc; internal NativeRect Rect; }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window,out NativeRect rectangle);

    internal Rectangle BodyBounds
    {
        get{
            Rectangle area=ClientRectangle;
            NativeRect header;
            IntPtr hwnd=SendMessage(Handle,GetListHeader,IntPtr.Zero,IntPtr.Zero);
            if(hwnd!=IntPtr.Zero&&GetWindowRect(hwnd,out header))
                area.Y=PointToClient(new Point(header.Left,header.Bottom)).Y;
            area.Y=Math.Max(0,Math.Min(ClientSize.Height,area.Y));
            area.Height=ClientSize.Height-area.Y;
            return area;
        }
    }

    protected override void WndProc(ref Message m)
    {
        var draw=DrawBody;
        if(draw==null||m.Msg!=ReflectedNotify||m.LParam==IntPtr.Zero||View!=View.Details||
           ((Notice)Marshal.PtrToStructure(m.LParam,typeof(Notice))).Code!=CustomDraw){
            base.WndProc(ref m);return;
        }
        var paint=(PaintNotice)Marshal.PtrToStructure(m.LParam,typeof(PaintNotice));
        base.WndProc(ref m);
        if(paint.Stage==PrePaint){m.Result=new IntPtr(m.Result.ToInt64()|NotifyPostPaint);return;}
        if(paint.Stage!=PostPaint||paint.Dc==IntPtr.Zero)return;

        // Draw into the list's own buffered paint pass; leave rows, selection,
        // header and scrollbars to the native list.
        Rectangle body=BodyBounds;
        if(body.Height<=0||body.Width<=0)return;
        BodyPaints++;
        using(var g=Graphics.FromHdc(paint.Dc))
        {
            if(Items.Count==0){draw(this,g,body);return;}
            Rectangle last=GetItemRect(Items.Count-1);
            int bottom=Math.Max(body.Top,Math.Min(body.Bottom,last.Bottom));
            if(bottom<body.Bottom)draw(this,g,Rectangle.FromLTRB(body.Left,bottom,body.Right,body.Bottom));
            var top=TopItem;
            if(top!=null)
            {
                int right=Math.Max(body.Left,GetItemRect(top.Index).Right);
                if(right<body.Right&&bottom>body.Top)
                    draw(this,g,Rectangle.FromLTRB(right,body.Top,body.Right,bottom));
            }
        }
    }
}