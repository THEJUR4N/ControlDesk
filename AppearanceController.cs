using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using ControlDeskAppearance;

internal sealed class AppearanceController : IDisposable
{
    private readonly Form owner;
    private readonly AnimationSurface surface;
    private readonly Theme theme = new Theme();
    private readonly Timer ticker = new Timer { Interval = 25 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private Bitmap frame, presented;
    private double time, last;
    private bool disposed, editorOpen;


    internal AppearanceController(Form owner, AnimationSurface surface)
    {
        if (owner == null || surface == null) throw new ArgumentNullException(owner == null ? "owner" : "surface");
        this.owner = owner;
        this.surface = surface;
        theme.DrawLiveList=PaintListSurface;
        owner.Disposed+=DisposeOwner;
        owner.VisibleChanged+=Redraw;
        owner.Resize+=Redraw;
        surface.ClientSizeChanged+=Redraw;
        ticker.Tick+=Animate;
        Apply();
    }

    internal void Open()
    {
        if (disposed || editorOpen) return;
        editorOpen=true;
        try { Studio.Appearance(owner,theme,Apply); }
        finally { editorOpen=false; }
    }

    internal void Style(Control control)
    {
        if (!disposed && control!=null) theme.Apply(control);
    }

    private bool CanAnimate
    {
        get {return owner.Visible&&owner.WindowState!=FormWindowState.Minimized&&theme.ShowsBackground&&theme.Motion&&
                   (theme.Whole&&theme.Effect!=Effects.None||theme.Gradient.Active&&theme.GradientAnimation.Active);}
    }

    private void Redraw(object sender,EventArgs e)
    {
        if(disposed)return;
        if(!owner.Visible||owner.WindowState==FormWindowState.Minimized){ticker.Stop();return;}
        Render();
        UpdateTimer();
    }

    private void UpdateTimer()
    {
        if(CanAnimate){if(!ticker.Enabled){last=clock.Elapsed.TotalSeconds;ticker.Start();}}
        else ticker.Stop();
    }

    private void Animate(object sender,EventArgs e)
    {
        if(!CanAnimate){ticker.Stop();return;}
        double now=clock.Elapsed.TotalSeconds;
        time+=Math.Min(.2,Math.Max(0,now-last));last=now;
        Render();
    }

    private void Apply()
    {
        if(disposed)return;
        theme.Apply(owner);
        SetLayerColors(surface,theme.ShowsBackground);
        if(theme.ShowsBackground)Render();
        else ReleaseFrame();
        ApplyNativeSurfaces(surface);
        foreach(Form owned in owner.OwnedForms)
            if(owned is CalibrationForm&&!owned.IsDisposed)theme.Apply(owned);
        surface.Invalidate(true);
        UpdateTimer();
    }

    private void SetLayerColors(Control branch,bool visible)
    {
        foreach(Control child in branch.Controls)
        {
            if(child is Label||child is AnimationRow)child.BackColor=Color.Transparent;
            var bar=child as AnimationRow;
            if(bar!=null)bar.Tint=Tint(theme.PanelFill);

            var rows=child as AnimationList;
            if(rows!=null){
                if(visible&&theme.Opacity<100)rows.DrawBody=PaintListBody;else rows.DrawBody=null;
            }
            var button=child as MotionButton;
            if(button!=null){
                if(visible)button.PaintSurface=PaintLiveSurface;
                else button.PaintSurface=null;
            }
            SetLayerColors(child,visible);
        }
    }

    private Color Tint(Color color){return Color.FromArgb((theme.Opacity*255+50)/100,color);}

    private void ApplyNativeSurfaces(Control branch)
    {
        foreach(Control child in branch.Controls)
        {
            if(child is ListView||child is ComboBox)
            {
                // Native base color is also used when animation is disabled.
                // Match the underlying layer using its color at the control center.
                Color behind=SampleSurface(child,child.ClientRectangle);
                child.BackColor=theme.Readable(Effects.Mix(behind,theme.ListFill,theme.Opacity/100.0));
                child.ForeColor=theme.Ink;
            }
            ApplyNativeSurfaces(child);
        }
    }

    private Point SurfaceOrigin(Control control,Point offset)
    {
        for(Control cursor=control;cursor!=null&&cursor!=surface;cursor=cursor.Parent)
            offset.Offset(cursor.Location);
        return offset;
    }

    private Color SampleSurface(Control control,Rectangle target)
    {
        if(frame==null||surface.Width<=0||surface.Height<=0)return theme.Backdrop;
        Point point=SurfaceOrigin(control,new Point(target.X+target.Width/2,target.Y+target.Height/2));
        int x=Math.Min(frame.Width-1,Math.Max(0,(int)((long)point.X*frame.Width/surface.Width)));
        int y=Math.Min(frame.Height-1,Math.Max(0,(int)((long)point.Y*frame.Height/surface.Height)));
        return frame.GetPixel(x,y);
    }

    private void Render()
    {
        if(disposed||!theme.ShowsBackground||surface.IsDisposed||owner.WindowState==FormWindowState.Minimized)return;
        var size=surface.ClientSize;
        if(size.Width<2||size.Height<2)return;

        Size raster=size;
        if((theme.Whole&&theme.Effect==20)||(theme.Motion&&theme.Gradient.Active&&theme.GradientAnimation.Active))
        {
            double scale=Math.Min(1,Math.Min(540.0/size.Width,330.0/size.Height));
            raster=new Size(Math.Max(2,(int)Math.Round(size.Width*scale)),Math.Max(2,(int)Math.Round(size.Height*scale)));
        }
        bool needsNew=frame==null||frame.Size!=raster;
        Bitmap next=needsNew?new Bitmap(raster.Width,raster.Height,PixelFormat.Format32bppPArgb):frame;
        try
        {
            var renderWatch=Stopwatch.StartNew();
            using(var g=Graphics.FromImage(next))
            {
                g.Clear(theme.Canvas);
                Effects.Draw(g,raster.Width,raster.Height,theme,time,false,theme.Whole);
            }
            if(needsNew)
            {
                Bitmap old=frame;frame=next;
                if(old!=null)old.Dispose();
            }
            Present(next,size);
            FrameCount++;
            LastRenderMilliseconds=renderWatch.Elapsed.TotalMilliseconds;
            // Protect the UI thread on expensive combinations of effects.
            double ms=LastRenderMilliseconds;
            renderAverage=renderAverage==0?ms:renderAverage*.88+ms*.12;
            int desired=renderAverage>20?50:renderAverage>11?33:25;
            if(ticker.Interval!=desired)ticker.Interval=desired;
        }
        catch
        {
            if(needsNew && frame!=next)next.Dispose();
            throw;
        }
        surface.Invalidate();
        InvalidateLiveChildren(surface,(FrameCount%3)==0);
    }

    private void Present(Bitmap source,Size size)
    {
        // The animation is simulated once. Resample once for the entire window
        // so the native table and its surrounding surface use identical pixels.
        if(source.Size==size)
        {
            if(presented!=null){presented.Dispose();presented=null;}
            surface.Frame=source;
            return;
        }
        if(presented==null||presented.Size!=size)
        {
            if(presented!=null)presented.Dispose();
            presented=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        }
        using(var g=Graphics.FromImage(presented))
        using(var edges=new ImageAttributes())
        {
            edges.SetWrapMode(WrapMode.TileFlipXY);
            g.CompositingMode=CompositingMode.SourceCopy;
            g.InterpolationMode=InterpolationMode.Bilinear;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(source,new Rectangle(Point.Empty,size),0,0,source.Width,source.Height,GraphicsUnit.Pixel,edges);
        }
        surface.Frame=presented;
    }

    internal int FrameCount { get; private set; }
    internal double LastRenderMilliseconds { get; private set; }
    private double renderAverage;

    private static void InvalidateLiveChildren(Control parent,bool buttons)
    {
        foreach(Control child in parent.Controls)
        {
            if(!child.Visible)continue;
            if(child is Label||child is Panel||child is GroupBox)
            {
                child.Invalidate();
                InvalidateLiveChildren(child,buttons);
            }
            else if(buttons&&child is MotionButton&&((MotionButton)child).PaintSurface!=null)child.Invalidate();
            else
            {

                var animatedList=child as AnimationList;
                if(animatedList!=null)
                {
                    if(animatedList.DrawBody!=null)animatedList.Invalidate(animatedList.BodyBounds);
                    continue;
                }
                var rows=child as ListView;
                if(rows==null||rows.Items.Count==0)continue;
                // Only the painted rows sample the animation. Skip the header and empty list.
                var top=rows.TopItem;
                if(top==null)continue;
                Rectangle row=top.Bounds;
                int height=Math.Min(rows.ClientSize.Height-row.Top,(rows.Items.Count-top.Index)*row.Height);
                if(height>0)rows.Invalidate(new Rectangle(0,row.Top,rows.ClientSize.Width,height));
            }
        }
    }


    private void PaintListBody(AnimationList list,Graphics g,Rectangle target)
    {
        PaintLiveSurface(list,g,target,theme.ListFill,false);
    }
    private Color PaintListSurface(ListView list,Graphics g,Rectangle target,Color fill)
    {
        return theme.Opacity>=100 ? Color.Empty : PaintLiveSurface(list,g,target,fill,theme.Opacity>0);
    }
    private Color PaintLiveSurface(Control control,Graphics g,Rectangle target,Color fill){return PaintLiveSurface(control,g,target,fill,true);}
    private Color PaintLiveSurface(Control control,Graphics g,Rectangle target,Color fill,bool protectText)
    {
        Bitmap frame=surface.Frame;
        if(frame==null||!theme.ShowsBackground||target.Width<=0||target.Height<=0||
           control.FindForm()!=owner||!control.IsHandleCreated||!surface.IsHandleCreated)return Color.Empty;
        Point origin=SurfaceOrigin(control,target.Location);
        Rectangle sample=Rectangle.Intersect(new Rectangle(origin,target.Size),surface.ClientRectangle);
        var state=g.Save();
        try
        {
            g.SetClip(target,CombineMode.Intersect);
            if(sample.Width!=target.Width||sample.Height!=target.Height)
                using(var baseTint=new SolidBrush(theme.Canvas))g.FillRectangle(baseTint,target);
            if(!sample.IsEmpty)BlitAligned(frame,g,sample,new Point(target.X+sample.X-origin.X,target.Y+sample.Y-origin.Y));
            if(theme.Opacity>0)using(var tint=new SolidBrush(Tint(fill)))g.FillRectangle(tint,target);
            int x=(int)((sample.X+sample.Width*.5)*frame.Width/surface.ClientSize.Width);
            int y=(int)((sample.Y+sample.Height*.5)*frame.Height/surface.ClientSize.Height);
            Color sampleColor=sample.IsEmpty?theme.Canvas:frame.GetPixel(x,y);
            Color background=Effects.Mix(sampleColor,fill,theme.Opacity/100.0);
            if(protectText)
            {
                Color readable=theme.Readable(background);
                if(readable.ToArgb()!=background.ToArgb())
                    using(var backgroundBrush=new SolidBrush(readable))g.FillRectangle(backgroundBrush,target);
            }
            return theme.Ink;
        }
        finally { g.Restore(state); }
    }

    internal static void BlitAligned(Bitmap bitmap,Graphics g,Rectangle sample,Point destination)
    {
        var state=g.Save();
        try
        {
            var target=new Rectangle(destination,sample.Size);
            g.SetClip(target,CombineMode.Intersect);
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(bitmap,target,sample,GraphicsUnit.Pixel);
        }
        finally{g.Restore(state);}
    }

    private void ReleaseFrame()
    {
        Bitmap old=frame;frame=null;
        surface.Frame=null;
        if(old!=null)old.Dispose();
        if(presented!=null){presented.Dispose();presented=null;}
    }

    private void DisposeOwner(object sender,EventArgs e){Dispose();}
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        ticker.Stop();
        ticker.Tick-=Animate;
        ticker.Dispose();
        owner.Disposed-=DisposeOwner;
        owner.VisibleChanged-=Redraw;
        owner.Resize-=Redraw;
        surface.ClientSizeChanged-=Redraw;
        theme.DrawLiveList=null;
        ReleaseFrame();
        theme.Dispose();
    }
}
