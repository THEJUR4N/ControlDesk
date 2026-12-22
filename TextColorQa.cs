using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ControlDeskAppearance;
internal static class TextColorQa
{
    private static bool HasInk(Control c,Color ink,int left)
    {
        using(var bmp=new Bitmap(c.Width,c.Height)){
            c.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));
            int hits=0;
            for(int y=2;y<bmp.Height-2;y++)for(int x=left;x<bmp.Width-2;x++){
                Color pix=bmp.GetPixel(x,y);
                if(Math.Abs(ink.R-pix.R)<=8&&Math.Abs(ink.G-pix.G)<=8&&Math.Abs(ink.B-pix.B)<=8) hits++;
            }
            return hits>=5;
        }
    }
    private static bool ErasesOldPixels(MotionCheckBox c)
    {
        Action<Bitmap,Color> stamp=delegate(Bitmap bmp, Color color){
            using(var graphics=Graphics.FromImage(bmp)){
                graphics.Clear(color);
                var handler=typeof(MotionCheckBox).GetMethod("OnPaint",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                using(var args=new PaintEventArgs(graphics,c.ClientRectangle))handler.Invoke(c,new object[]{args});
            }
        };
        using(var dirty=new Bitmap(c.Width,c.Height))
        using(var clean=new Bitmap(c.Width,c.Height)){
            stamp(dirty,Color.Magenta);
            stamp(clean,Color.Green);
            for(int y=0;y<dirty.Height;y++)for(int x=0;x<dirty.Width;x++)
                if(dirty.GetPixel(x,y).ToArgb()!=clean.GetPixel(x,y).ToArgb())return false;
            return true;
        }
    }
    private static bool Exists(Control root,string text)
    {
        return root.Text==text||root.Controls.Cast<Control>().Any(c=>Exists(c,text));
    }
    private static bool VerifyScroll(Form modal)
    {
        modal.Size=modal.MinimumSize;
        modal.PerformLayout();
        var viewport=modal.Controls.Find("AparienciaDesplazable",true).FirstOrDefault() as Panel;
        var body=modal.Controls.Find("SeccionesApariencia",true).FirstOrDefault() as TableLayoutPanel;
        var footer=modal.Controls.Find("PieApariencia",true).FirstOrDefault() as FlowLayoutPanel;
        if(viewport==null||body==null||footer==null)return false;
        body.PerformLayout();viewport.PerformLayout();
        var controls=body.Controls.Cast<Control>().Select(c=>c.Bounds).Where(r=>r.Width>2).OrderBy(r=>r.Top).ToList();
        for(int i=1;i<controls.Count;i++)if(controls[i].Top<controls[i-1].Bottom)return false;
        if(!viewport.VerticalScroll.Visible||viewport.HorizontalScroll.Visible||footer.Top<viewport.Bottom)return false;
        var locked=footer.Location;
        var last=body.Controls.Cast<Control>().OfType<TextBox>().LastOrDefault();
        if(last==null)return false;
        viewport.ScrollControlIntoView(last);
        int shifted=viewport.AutoScrollPosition.Y;
        var lastRect=viewport.RectangleToClient(last.RectangleToScreen(last.ClientRectangle));
        bool reached=shifted<0 && lastRect.Bottom<=viewport.ClientSize.Height && footer.Location==locked;
        viewport.AutoScrollPosition=Point.Empty;
        return reached;
    }
    internal static int Run()
    {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var form=new Form{ClientSize=new Size(550,260)})
        using(var theme=new Theme())
        {
            var label=new MotionCheckBox{Text="TEXTO BLOQUEADO",Dock=DockStyle.Top,Height=40,Enabled=false};
            var button=new MotionButton{Text="BOTÓN BLOQUEADO",Dock=DockStyle.Top,Height=42,Enabled=false};
            form.Controls.Add(label);form.Controls.Add(button);
            int code=11;
            form.Shown+=delegate{
                try {
                    theme.Dark=false;theme.TextColor=Color.White;theme.Apply(form);
                    if(label.ForeColor.ToArgb()!=Color.White.ToArgb()||button.ForeColor.ToArgb()!=Color.White.ToArgb()||
                        !HasInk(label,Color.White,22)||!HasInk(button,Color.White,22)){code=12;return;}
                    var violet=Color.FromArgb(231,155,245);
                    theme.TextColor=violet;theme.Apply(form);
                    if(!HasInk(label,violet,22)||!HasInk(button,violet,22)){code=13;return;}
                    if(!ErasesOldPixels(label)){code=15;return;}
                    label.Enabled=true;
                    foreach(var state in new[]{CheckState.Unchecked,CheckState.Checked,CheckState.Indeterminate}){
                        label.CheckState=state;
                        if(!ErasesOldPixels(label)){code=16;return;}
                    }
                    bool picker=false;
                    using(var watch=new Timer{Interval=180})
                    {
                        int attempts=0;
                        watch.Tick+=delegate{
                            var modal=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x!=form && x.Text.StartsWith("Apariencia"));
                            if(modal!=null && Exists(modal,"Color del texto") && Exists(modal,"Volver a blanco")){
                                picker=VerifyScroll(modal);
                                modal.DialogResult=DialogResult.Cancel;modal.Close();watch.Stop();
                            }else if(++attempts>=25){
                                if(modal!=null)modal.Close();watch.Stop();
                            }
                        };
                        watch.Start();
                        Studio.Appearance(form,theme,delegate{});
                    }
                    code=picker?0:14;
                } finally {form.BeginInvoke((MethodInvoker)delegate{form.Close();});}
            };
            form.ShowDialog();return code;
        }
    }
}
