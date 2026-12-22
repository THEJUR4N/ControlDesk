using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;



namespace ControlDeskAppearance {
class Theme : IDisposable {
    internal Func<ListView,Graphics,Rectangle,Color,Color> DrawLiveList;
    public bool Dark=true,Motion=true;
    public Color TextColor=Color.White;
    private static double Linear(byte b){double v=b/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
    private static double Luma(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    private static double Contrast(Color a,Color b){double x=Luma(a),y=Luma(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
    internal Color Readable(Color background)
    {
        if(Contrast(background,Ink)>=4.5)return background;
        Color goal=Contrast(Color.Black,Ink)>=Contrast(Color.White,Ink)?Color.Black:Color.White;
        for(int step=1;step<=12;step++){
            Color candidate=Effects.Mix(background,goal,step/12d);
            if(Contrast(candidate,Ink)>=4.5)return candidate;
        }
        return goal;
    }
    public int Effect=Effects.None,Opacity=65;
    public bool Whole=true;
    internal readonly GalaxyHaze GalaxyHaze=new GalaxyHaze();
    public readonly GradientMesh Gradient=new GradientMesh();
    public readonly GradientMotion GradientAnimation=new GradientMotion();
    public bool ShowsBackground{get{return Whole||Gradient.Active;}}
    public Color Accent=Color.FromArgb(36,106,214);
    public Color Canvas{get{return Dark?Color.FromArgb(13,19,30):Color.FromArgb(243,246,251);}}
    public Color Card{get{return Dark?Color.FromArgb(25,35,50):Color.White;}}
    public Color Backdrop{get{return Effects.Mix(Canvas,Accent,Dark?.20:.09);}}
    public Color Surface(Color fill){return Readable(Effects.Mix(Backdrop,fill,Opacity/100.0));}
    internal Color PanelFill{get{return Effects.Mix(Card,Accent,Dark?.28:.18);}}
    internal Color ListFill{get{return Effects.Mix(Card,Accent,Dark?.36:.25);}}
    internal Color ButtonFill{get{return Effects.Mix(Accent,Card,Dark?.18:.10);}}
    public Color PanelSurface{get{return Surface(PanelFill);}}
    public Color FieldSurface{get{return Surface(ListFill);}}
    public Color RowSurface{get{return Surface(Effects.Mix(Card,Accent,Dark?.26:.17));}}
    public Color HeaderSurface{get{return Surface(Effects.Mix(Card,Accent,Dark?.58:.42));}}
    public Color SelectionSurface{get{return Surface(ButtonFill);}}
    public Color SelectionInk{get{return Ink;}}
    public Color Ink{get{return Color.FromArgb(255,TextColor.R,TextColor.G,TextColor.B);}}
    public Color Muted{get{return Ink;}}
    public Theme(){try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\ControlDesk\Aspecto")){
        if(key!=null){TextColor=Color.FromArgb(Convert.ToInt32(key.GetValue("TextRgb",Color.White.ToArgb())));Dark=Convert.ToInt32(key.GetValue("Oscuro",1))!=0;Motion=Convert.ToInt32(key.GetValue("Movimiento",1))!=0;int old=Math.Max(0,Math.Min(2,Convert.ToInt32(key.GetValue("Acento",0))));
            Accent=Color.FromArgb(Convert.ToInt32(key.GetValue("RGB",new[]{Accent,Color.FromArgb(0,115,95),Color.FromArgb(109,78,192)}[old].ToArgb())));
            Effect=Math.Max(0,Math.Min(Effects.Names.Length-1,Convert.ToInt32(key.GetValue("Efecto",Effects.None))));
            Whole=Convert.ToInt32(key.GetValue("Fondo",1))!=0;Opacity=Math.Max(0,Math.Min(100,Convert.ToInt32(key.GetValue("Opacidad",65))));Gradient.Load(key.GetValue("GradienteLibre",""));GradientAnimation.Load(key.GetValue("MovimientoGradiente",""));}
    }}catch{}}
    public void Save(){using(var key=Registry.CurrentUser.CreateSubKey(@"Software\ControlDesk\Aspecto")){key.SetValue("TextRgb",Ink.ToArgb());key.SetValue("Oscuro",Dark?1:0);key.SetValue("Movimiento",Motion?1:0);key.SetValue("RGB",Accent.ToArgb());key.SetValue("Efecto",Effect);key.SetValue("Fondo",Whole?1:0);key.SetValue("Opacidad",Opacity);key.SetValue("GradienteLibre",Gradient.Serialize());key.SetValue("MovimientoGradiente",GradientAnimation.Save());}}
    void ApplyButton(Button button){
        button.UseVisualStyleBackColor=false;button.FlatStyle=FlatStyle.Flat;
        button.FlatAppearance.BorderColor=Accent;
        button.FlatAppearance.MouseOverBackColor=Surface(Effects.Mix(Accent,Canvas,.22));
        button.FlatAppearance.MouseDownBackColor=Surface(Effects.Mix(Accent,Canvas,.34));
        button.BackColor=SelectionSurface;button.ForeColor=SelectionInk;
        var live=button as MotionButton;
        if(live!=null){live.Contrast=Readable;live.Fill=ButtonFill;live.Hover=Effects.Mix(ButtonFill,Canvas,.2);live.Pressed=Effects.Mix(ButtonFill,Canvas,.4);live.Border=Surface(Accent);}
    }
    internal void ApplyCombo(ComboBox combo){
        combo.FlatStyle=FlatStyle.Flat;combo.BackColor=FieldSurface;combo.ForeColor=Ink;
        combo.DrawMode=DrawMode.OwnerDrawFixed;
        combo.DrawItem-=DrawChoice;combo.DrawItem+=DrawChoice;
    }
    void DrawChoice(object sender,DrawItemEventArgs e){
        var combo=sender as ComboBox;var list=sender as ListBox;
        if(e.Index<0)return;
        string text=combo!=null?combo.GetItemText(combo.Items[e.Index]):list.GetItemText(list.Items[e.Index]);
        bool selected=(e.State&DrawItemState.Selected)!=0;
        PaintChoice(e.Graphics,e.Bounds,text,e.Font,selected?SelectionSurface:FieldSurface,selected?SelectionInk:Ink);
        if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
    }
    static void PaintChoice(Graphics g,Rectangle rect,string text,Font font,Color background,Color foreground){
        using(var fill=new SolidBrush(background))g.FillRectangle(fill,rect);
        DrawCaption(g,rect,text,font,foreground);
    }
    static void DrawCaption(Graphics g,Rectangle rect,string text,Font font,Color foreground){
        rect.Inflate(-4,0);
        if(rect.Width>0)TextRenderer.DrawText(g,text,font,rect,foreground,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
    }
    void DrawColumn(object sender,DrawListViewColumnHeaderEventArgs e){
        PaintChoice(e.Graphics,e.Bounds,e.Header.Text,e.Font,HeaderSurface,Ink);
    }
    void DrawListRow(object sender,DrawListViewItemEventArgs e){
        if(((ListView)sender).View!=View.Details)e.DrawDefault=true;
    }
    public void Dispose(){Gradient.Dispose();GalaxyHaze.Dispose();}
    void DrawListCell(object sender,DrawListViewSubItemEventArgs e){
        bool status=!e.Item.UseItemStyleForSubItems&&e.Header.Text=="Resultado";
        var bg=e.Item.Selected?SelectionSurface:status?e.SubItem.BackColor:(e.ItemIndex%2==0?FieldSurface:RowSurface);
        var fg=Ink;
        bg=Readable(bg);
        Color live=!e.Item.Selected&&!status&&DrawLiveList!=null?DrawLiveList((ListView)sender,e.Graphics,e.Bounds,e.ItemIndex%2==0?Card:RowSurface):Color.Empty;
        if(live.IsEmpty)PaintChoice(e.Graphics,e.Bounds,e.SubItem.Text,e.Item.Font,bg,fg);
        else DrawCaption(e.Graphics,e.Bounds,e.SubItem.Text,e.Item.Font,live);
    }
    void DrawTab(object sender,DrawItemEventArgs e){
        var tab=(TabControl)sender;
        if(e.Index<0||e.Index>=tab.TabPages.Count)return;
        bool active=e.Index==tab.SelectedIndex;
        PaintChoice(e.Graphics,e.Bounds,tab.TabPages[e.Index].Text,e.Font,active?SelectionSurface:HeaderSurface,Ink);
        if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
    }
    public void Apply(Control root){
        root.ForeColor=Ink;
        root.BackColor=(root is Form || root is Panel || root is Label || root is CheckBox || root is TrackBar)?PanelSurface:FieldSurface;
        var button=root as Button;if(button!=null)ApplyButton(button);
        var combo=root as ComboBox;if(combo!=null)ApplyCombo(combo);
        var location=root as ListBox;if(location!=null){location.DrawMode=DrawMode.OwnerDrawFixed;location.DrawItem-=DrawChoice;location.DrawItem+=DrawChoice;}
        var reports=root as ListView;if(reports!=null){reports.OwnerDraw=true;reports.DrawColumnHeader-=DrawColumn;reports.DrawColumnHeader+=DrawColumn;reports.DrawItem-=DrawListRow;reports.DrawItem+=DrawListRow;reports.DrawSubItem-=DrawListCell;reports.DrawSubItem+=DrawListCell;}
        var tabs=root as TabControl;if(tabs!=null){tabs.DrawMode=TabDrawMode.OwnerDrawFixed;tabs.DrawItem-=DrawTab;tabs.DrawItem+=DrawTab;}
        var grid=root as DataGridView;
        if(grid!=null){grid.BackgroundColor=PanelSurface;grid.GridColor=Surface(Canvas);grid.DefaultCellStyle.BackColor=FieldSurface;grid.DefaultCellStyle.ForeColor=Ink;
            grid.AlternatingRowsDefaultCellStyle.BackColor=RowSurface;
            grid.DefaultCellStyle.SelectionBackColor=SelectionSurface;grid.DefaultCellStyle.SelectionForeColor=SelectionInk;
            grid.ColumnHeadersDefaultCellStyle.BackColor=HeaderSurface;grid.ColumnHeadersDefaultCellStyle.ForeColor=Ink;return;}
        foreach(Control child in root.Controls)Apply(child);
    }
}
static class Studio {
    static ComboBox Select(string[] choices,int index){
        var box=new AppearanceCombo{DropDownStyle=ComboBoxStyle.DropDownList,Width=280};box.Items.AddRange(choices);box.SelectedIndex=index;return box;
    }
    static Form Sheet(Form owner,string title,int width,int height){
        return new Form{Text=title+" · ControlDesk",Icon=owner.Icon,Size=new Size(width,height),MinimumSize=new Size(width-50,height-40),Font=owner.Font,StartPosition=FormStartPosition.CenterParent};
    }
    private static TableLayoutPanel AppearancePage(Form form)
    {
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty,Padding=Padding.Empty};
        shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var viewport=new AppearanceViewport{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty,Name="AparienciaDesplazable"};
        var page=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            Padding=new Padding(20,8,20,20),Margin=Padding.Empty,Name="SeccionesApariencia",ColumnCount=1};
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        viewport.Controls.Add(page);
        shell.Controls.Add(viewport,0,0);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,FlowDirection=FlowDirection.RightToLeft,
            Padding=new Padding(12,10,12,10),Margin=Padding.Empty,WrapContents=false,Name="PieApariencia"};
        var cancel=new MotionButton{Text="Cancelar",DialogResult=DialogResult.Cancel,AutoSize=true,Padding=new Padding(10,4,10,4)};
        var save=new MotionButton{Text="Guardar",DialogResult=DialogResult.OK,AutoSize=true,Padding=new Padding(10,4,10,4)};
        bar.Controls.Add(cancel);bar.Controls.Add(save);
        shell.Controls.Add(bar,0,1);form.Controls.Add(shell);form.CancelButton=cancel;form.AcceptButton=save;
        return page;
    }
    private static Label Line(string text,int width)
    {
        return new Label{Text=text,AutoSize=true,MaximumSize=new Size(width,0),Margin=new Padding(0,4,0,4)};
    }
    private static void AddRow(TableLayoutPanel panel,Control control,int after=9)
    {
        control.Anchor=AnchorStyles.Top|AnchorStyles.Left;
        control.Margin=new Padding(0,2,0,after);
        int row=panel.RowCount++;panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(control,0,row);
    }
    private static void AddSection(TableLayoutPanel panel,string title,string help)
    {
        var heading=Line(title,410);
        heading.Font=new Font(panel.Font,FontStyle.Bold);
        AddRow(panel,new Panel{Height=8,Width=1},2);
        AddRow(panel,heading,2);
        AddRow(panel,Line(help,410),8);
    }
    private sealed class AppearanceViewport : Panel
    {
        internal void Wheel(int delta)
        {
            int now=-AutoScrollPosition.Y;
            int max=Math.Max(0,DisplayRectangle.Height-ClientSize.Height);
            int advance=(int)Math.Round(-delta/120.0*Math.Max(40,SystemInformation.MouseWheelScrollLines*17));
            AutoScrollPosition=new Point(0,Math.Max(0,Math.Min(max,now+advance)));
        }
    }
    private sealed class AppearanceCombo : ComboBox
    {
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if(DroppedDown){base.OnMouseWheel(e);return;}
            for(Control p=Parent;p!=null;p=p.Parent)
                if(p is AppearanceViewport){((AppearanceViewport)p).Wheel(e.Delta);return;}
        }
    }
    internal static bool Appearance(Form owner,Theme theme,Action refreshOwner){
        bool dark=theme.Dark,whole=theme.Whole,motion=theme.Motion;
        int effect=theme.Effect,opacity=theme.Opacity;Color accent=theme.Accent,textColor=theme.TextColor;
        string initialMotion=theme.GradientAnimation.Save();
        using(var initialGradient=theme.Gradient.Copy())
        using(var dialog=Sheet(owner,"Apariencia",610,650)){
            dialog.MinimumSize=new Size(510,405);
            var panel=AppearancePage(dialog);var mode=Select(new[]{"Oscuro","Claro"},dark?0:1);
            var galleryOrder=new[]{Effects.None}.Concat(Enumerable.Range(0,Effects.Names.Length).Where(i=>i!=Effects.None)).ToArray();
            var gallery=Select(galleryOrder.Select(i=>Effects.Names[i]).ToArray(),Array.IndexOf(galleryOrder,effect));
            var all=new MotionCheckBox{Text="Fondo en toda la ventana principal",Checked=whole,AutoSize=true};
            var moving=new MotionCheckBox{Text="Animar el fondo",Checked=motion,AutoSize=true};
            var slider=new TrackBar{Width=350,Minimum=0,Maximum=100,TickFrequency=10,Value=100-opacity,AccessibleName="Transparencia de la interfaz"};
            var label=Line("",360);var color=new MotionButton{AutoSize=true};
            var inkRow=new FlowLayoutPanel{AutoSize=true,WrapContents=true,MaximumSize=new Size(430,0)};
            var chooseInk=new MotionButton{Text="Color del texto",AutoSize=true};
            var resetInk=new MotionButton{Text="Volver a blanco",AutoSize=true};
            var inkValue=Line("",340);
            inkRow.Controls.Add(chooseInk);inkRow.Controls.Add(resetInk);
            chooseInk.Click+=delegate{using(var picker=new ColorDialog{Color=theme.Ink,FullOpen=true,AnyColor=true})
                if(picker.ShowDialog(dialog)==DialogResult.OK){theme.TextColor=picker.Color;theme.Apply(dialog);inkValue.Text="Texto actual: #"+(theme.Ink.ToArgb()&0xffffff).ToString("X6");refreshOwner();}};
            resetInk.Click+=delegate{theme.TextColor=Color.White;theme.Apply(dialog);inkValue.Text="Texto actual: #FFFFFF";refreshOwner();};
            var hex=new TextBox{Width=150,MaxLength=7,Text="#"+(theme.Accent.ToArgb()&0xffffff).ToString("X6")};
            var gradientButtons=new FlowLayoutPanel{AutoSize=true,WrapContents=true,MaximumSize=new Size(430,0)};
            var editGradient=new MotionButton{Text="Configurar gradiente",AutoSize=true};
            var resetGradient=new MotionButton{Text="Restablecer gradiente",AutoSize=true};
            var animateGradient=new MotionButton{Text="Animación del gradiente",AutoSize=true};
            gradientButtons.Controls.Add(editGradient);gradientButtons.Controls.Add(resetGradient);
            AddSection(panel,"Tema y texto","El tema cambia el fondo. El color del texto se elige por separado.");
            AddRow(panel,mode,11);AddRow(panel,inkRow,4);AddRow(panel,inkValue,12);
            AddSection(panel,"Fondo y animación","Elige el efecto y dónde se muestra.");
            AddRow(panel,gallery,12);AddRow(panel,moving,8);AddRow(panel,all,12);
            AddSection(panel,"Gradiente","Crea o restablece el gradiente y ajusta su movimiento.");
            AddRow(panel,gradientButtons,8);AddRow(panel,animateGradient,12);
            AddSection(panel,"Transparencia y acento","Ajusta la transparencia sin cambiar el color del texto.");
            AddRow(panel,label,3);AddRow(panel,slider,10);AddRow(panel,color,8);
            AddRow(panel,Line("Color de acento hexadecimal (#RRGGBB)",410),3);
            AddRow(panel,hex,14);
            Action refresh=delegate{theme.Dark=mode.SelectedIndex==0;theme.Effect=galleryOrder[gallery.SelectedIndex];theme.Whole=all.Checked;theme.Motion=moving.Checked;theme.Opacity=100-slider.Value;
                label.Text="Transparencia de la interfaz (texto visible): "+slider.Value+" %";
                theme.Apply(dialog);resetGradient.Enabled=theme.Gradient.Points.Count>0;color.Text="Color de acento   "+ColorTranslator.ToHtml(theme.Accent);color.BackColor=theme.Surface(theme.Accent);color.ForeColor=theme.Ink;inkValue.Text="Texto actual: #"+(theme.Ink.ToArgb()&0xffffff).ToString("X6");refreshOwner();};
            editGradient.Click+=delegate{if(GradientEditor.Edit(dialog,theme,owner.ClientSize))refresh();};
            resetGradient.Click+=delegate{theme.Gradient.Load("");refresh();};
            animateGradient.Click+=delegate{if(GradientMotionEditor.Edit(dialog,theme))refresh();};
            mode.SelectedIndexChanged+=delegate{refresh();};gallery.SelectedIndexChanged+=delegate{refresh();};all.CheckedChanged+=delegate{refresh();};moving.CheckedChanged+=delegate{refresh();};
            slider.ValueChanged+=delegate{refresh();};
            hex.TextChanged+=delegate{string value=hex.Text.TrimStart('#');int rgb;if(value.Length==6 && Int32.TryParse(value,System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out rgb)){theme.Accent=Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);refresh();}};
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs args){if(dialog.DialogResult==DialogResult.OK && !System.Text.RegularExpressions.Regex.IsMatch(hex.Text,@"^#?[0-9a-fA-F]{6}$")){args.Cancel=true;MessageBox.Show(dialog,"Escribe seis dígitos hexadecimales, por ejemplo #2C8EFF.");hex.Focus();}};
            color.Click+=delegate{using(var picker=new ColorDialog{Color=theme.Accent,FullOpen=true,AnyColor=true})if(picker.ShowDialog(dialog)==DialogResult.OK){hex.Text="#"+(picker.Color.ToArgb()&0xffffff).ToString("X6");}};
            refresh();
            if(dialog.ShowDialog(owner)!=DialogResult.OK){theme.Dark=dark;theme.Whole=whole;theme.Motion=motion;theme.Effect=effect;theme.Opacity=opacity;theme.Accent=accent;theme.TextColor=textColor;theme.Gradient.Replace(initialGradient);theme.GradientAnimation.Load(initialMotion);refreshOwner();return false;}
            refresh();try{theme.Save();}catch{MessageBox.Show(owner,"El aspecto se aplicó solo a esta sesión.");}return true;
        }
    }
}
internal sealed class MotionButton : Button {
    internal Func<Control,Graphics,Rectangle,Color,Color> PaintSurface;
    internal Color Fill,Hover,Pressed,Border;
    internal Func<Color,Color> Contrast;
    bool hover,pressed;
    public MotionButton(){DoubleBuffered=true;}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left){pressed=true;Invalidate();}}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){pressed=false;Invalidate();}}
    protected override void OnPaint(PaintEventArgs e){
        if(Contrast==null){base.OnPaint(e);return;}
        var box=ClientRectangle;
        if(box.Width<2||box.Height<2)return;
        Color fill=pressed&&hover?Pressed:hover?Hover:Fill;
        if(!Enabled)fill=Effects.Mix(fill,BackColor,.30);
        Color ink=PaintSurface==null?Color.Empty:PaintSurface(this,e.Graphics,box,fill);
        if(ink.IsEmpty){using(var brush=new SolidBrush(Contrast(fill)))e.Graphics.FillRectangle(brush,box);}
        ink=ForeColor;
        using(var border=new Pen(Enabled?Border:Effects.Mix(Border,BackColor,.45)))e.Graphics.DrawRectangle(border,0,0,box.Width-1,box.Height-1);
        TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
        if(!UseMnemonic)flags|=TextFormatFlags.NoPrefix;
        else if(!ShowKeyboardCues)flags|=TextFormatFlags.HidePrefix;
        box.Inflate(-5,-2);
        TextRenderer.DrawText(e.Graphics,Text,Font,box,ink,flags);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,box);
    }
}
internal sealed class MotionCheckBox : CheckBox {
    public MotionCheckBox(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
            ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque|ControlStyles.ResizeRedraw,true);
    }
    private Color OpaqueBackground()
    {
        for(Control c=this;c!=null;c=c.Parent)
            if(!c.BackColor.IsEmpty && c.BackColor.A==255)return c.BackColor;
        return SystemColors.Control;
    }
    protected override void OnPaint(PaintEventArgs e){
        var bounds=ClientRectangle;
        if(bounds.Width<=0||bounds.Height<=0)return;
        Color background=OpaqueBackground();
        // Paint the entire backing once; no parent-background or native glyph rendering
        // can copy pixels from the window below, even on a partial invalidation.
        using(var brush=new SolidBrush(background))e.Graphics.FillRectangle(brush,bounds);
        int glyph=Math.Max(1,Math.Min(bounds.Height-2,(int)Math.Round(14*e.Graphics.DpiX/96d)));
        int x=Padding.Left,y=(bounds.Height-glyph)/2;
        var square=new Rectangle(x,y,glyph,glyph);
        Color border=Effects.Mix(background,ForeColor,Enabled?.82:.58);
        Color fill=CheckState==CheckState.Unchecked?background:Effects.Mix(background,ForeColor,Enabled?.28:.14);
        using(var chip=new SolidBrush(fill))e.Graphics.FillRectangle(chip,square);
        using(var pen=new Pen(border))e.Graphics.DrawRectangle(pen,square.X,square.Y,Math.Max(0,glyph-1),Math.Max(0,glyph-1));
        if(glyph>=8 && CheckState!=CheckState.Unchecked)
        {
            using(var mark=new Pen(ForeColor,Math.Max(1,glyph/7f)))
            {
                if(CheckState==CheckState.Indeterminate)e.Graphics.DrawLine(mark,x+glyph*.22f,y+glyph*.5f,x+glyph*.78f,y+glyph*.5f);
                else e.Graphics.DrawLines(mark,new[]{new PointF(x+glyph*.2f,y+glyph*.53f),
                    new PointF(x+glyph*.43f,y+glyph*.73f),new PointF(x+glyph*.80f,y+glyph*.28f)});
            }
        }
        int start=x+glyph+5;
        var rect=new Rectangle(start,0,Math.Max(0,bounds.Width-start-Padding.Right),bounds.Height);
        var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|
            TextFormatFlags.PreserveGraphicsClipping|TextFormatFlags.PreserveGraphicsTranslateTransform;
        if(!UseMnemonic)flags|=TextFormatFlags.NoPrefix;
        else if(!ShowKeyboardCues)flags|=TextFormatFlags.HidePrefix;
        if(rect.Width>0)TextRenderer.DrawText(e.Graphics,Text,Font,rect,ForeColor,flags);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,rect,ForeColor,background);
    }
}
}
