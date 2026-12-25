using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Palm {
internal static class PaintKit {
    public static readonly Color Ink=Color.FromArgb(26,39,48), Green=Color.FromArgb(0,111,90),
        Muted=Color.FromArgb(84,102,112), Paper=Color.FromArgb(245,248,247),
        Pale=Color.FromArgb(214,244,232), Line=Color.FromArgb(221,229,227);
    public static GraphicsPath Path(RectangleF b,float r) {
        GraphicsPath a=new GraphicsPath();
        a.AddArc(b.Left,b.Top,2*r,2*r,180,90);a.AddArc(b.Right-2*r,b.Top,2*r,2*r,270,90);
        a.AddArc(b.Right-2*r,b.Bottom-2*r,2*r,2*r,0,90);a.AddArc(b.Left,b.Bottom-2*r,2*r,2*r,90,90);
        a.CloseFigure();return a;
    }
    public static void Fill(Graphics g,Color c,float x,float y,float w,float h,float r) {
        using(GraphicsPath path=Path(new RectangleF(x,y,w,h),r))
        using(SolidBrush b=new SolidBrush(c))g.FillPath(b,path);
    }
    public static void Text(Graphics g,string s,float x,float y,float w,float h,float px,Color c,bool bold=false,bool center=false) {
        using(Font f=new Font(Lang.T("Microsoft YaHei UI","Segoe UI"),px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(Brush b=new SolidBrush(c))
        using(StringFormat sf=new StringFormat{LineAlignment=StringAlignment.Center,Alignment=center?StringAlignment.Center:StringAlignment.Near,FormatFlags=StringFormatFlags.NoWrap})
        g.DrawString(s,f,b,new RectangleF(x,y,w,h),sf);
    }
    public static void Setup(Graphics g,float d) {
        g.ScaleTransform(d,d);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
    }
}
internal sealed class Hint:Form {
    readonly float scale=Win.Scale;
    string label;
    public Hint(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;BackColor=PaintKit.Ink;DoubleBuffered=true;
        ClientSize=new Size((int)(228*scale),(int)(36*scale));
        using(GraphicsPath path=PaintKit.Path(ClientRectangle,9*scale))Region=new Region(path);
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{CreateParams c=base.CreateParams;c.ExStyle|=0x08000000|0x80|0x20;return c;}}
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;PaintKit.Setup(g,scale);
        PaintKit.Text(g,label,0,0,228,36,14,Color.White,true,true);
    }
    public void Present(Point p,string s) {
        Rectangle a=Screen.FromPoint(p).WorkingArea;
        int gap=(int)(19*scale),x=p.X+gap,y=p.Y+gap;
        if(x+Width>a.Right)x=p.X-Width-gap;
        if(y+Height>a.Bottom)y=p.Y-Height-gap;
        Location=new Point(x,y);
        if(label!=s){label=s;Invalidate();}
        if(!Visible) Show();
    }
}
internal sealed class PanelWindow:Form {
    readonly float d=Win.Scale;
    readonly Prefs opt;
    readonly Action changed,undo,practice;
    readonly History history;
    int hover=-1,focus=-1;
    readonly Rectangle[] boxes={
        new Rectangle(506,14,34,34),new Rectangle(142,199,88,36),new Rectangle(235,199,88,36),
        new Rectangle(190,251,160,36),new Rectangle(356,251,160,36),
        new Rectangle(190,303,160,36),new Rectangle(356,303,160,36),
        new Rectangle(23,379,106,39),new Rectangle(137,379,115,39),new Rectangle(394,379,134,39),
        new Rectangle(405,14,94,34),new Rectangle(328,199,84,36),
        new Rectangle(417,199,99,36),new Rectangle(262,379,122,39)
    };
    readonly int[] tabOrder={1,2,11,12,3,4,5,6,7,8,13,9,10,0};
    void Advance(bool reverse){
        int n=tabOrder.Length,index=Array.IndexOf(tabOrder,focus);
        if(index<0)index=reverse?0:-1;
        do{
            index=(index+(reverse?n-1:1))%n;focus=tabOrder[index];
        }while(Disabled(focus));
    }
    bool Disabled(int i){return ((i==5||i==6)&&opt.Button>=Prefs.Left)||(i==8&&!history.Available);}
    public void UpdateTitle(){Text=Lang.Name+Lang.T(" · 设置"," · Settings");}
    public PanelWindow(Prefs settings,Action save,Action revert,Action test,History log) {
        opt=settings;changed=save;undo=revert;practice=test;history=log;
        UpdateTitle();Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
        ClientSize=new Size((int)(552*d),(int)(442*d));StartPosition=FormStartPosition.CenterScreen;
        BackColor=PaintKit.Paper;KeyPreview=true;
        KeyDown+=delegate(object s,KeyEventArgs k){if(k.KeyCode==Keys.Escape)Close();
            else if(k.KeyCode==Keys.Tab) {
                Advance(k.Shift);
                k.SuppressKeyPress=true;Invalidate();
            } else if(focus>=0&&(k.KeyCode==Keys.Enter||k.KeyCode==Keys.Space)){
                k.SuppressKeyPress=true;Choose(focus);
            }};
    }
    protected override CreateParams CreateParams {get{CreateParams cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;}}
    protected override void WndProc(ref Message m) {
        base.WndProc(ref m);
        if(m.Msg==0x84 && (int)m.Result==1) {
            Point p=PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
            if(p.Y<57*d&&Hit(p)<0)m.Result=(IntPtr)2;
        }
    }
    int Hit(Point p) {
        for(int i=0;i<boxes.Length;i++) if(boxes[i].Contains((int)(p.X/d),(int)(p.Y/d)))return i;
        return -1;
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        int i=Hit(e.Location);if(i==hover)return;
        hover=i;Cursor=hover<0||Disabled(i)?Cursors.Default:Cursors.Hand;Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) {hover=-1;Invalidate();}
    protected override void OnActivated(EventArgs e) {base.OnActivated(e);Invalidate();}
    protected override void OnMouseClick(MouseEventArgs e) {
        if(e.Button!=MouseButtons.Left)return;
        focus=-1;Choose(Hit(e.Location));
    }
    internal void Choose(int index) {
        if(Disabled(index))return;
        switch(index){
            case 0: Close();return;
            case 1:case 2:case 11:
                opt.Button=index==11?Prefs.Middle:index;
                opt.Chord=Keys.None;
                break;
            case 12:case 13:
                opt.Editing=true;
                try {
                    using(Form dialog=index==12?(Form)new BindingDialog(opt):
                        new OptionsDialog(opt,Environment.GetFolderPath(Environment.SpecialFolder.Startup))){
                        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                    }
                } finally {opt.Editing=false;}
                break;
            case 3: opt.Zones=false;break;
            case 4: opt.Zones=true;break;
            case 5: opt.NoTap=false;break;
            case 6: opt.NoTap=true;break;
            case 7: opt.Paused=!opt.Paused;break;
            case 8: undo();return;
            case 9: practice();return;
            case 10: Lang.Chinese=!Lang.Chinese;UpdateTitle();break;
            default:return;
        }
        changed();Invalidate();
    }
    void Option(Graphics g,int i,string text,bool selected) {
        Rectangle r=boxes[i];
        Color c=selected?PaintKit.Pale:hover==i?PaintKit.Line:PaintKit.Paper;
        PaintKit.Fill(g,c,r.X,r.Y,r.Width,r.Height,8);
        PaintKit.Text(g,text,r.X,r.Y,r.Width,r.Height,14,selected?PaintKit.Green:PaintKit.Muted,selected,true);
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;PaintKit.Setup(g,d);
        Color ink=PaintKit.Ink,green=PaintKit.Green,muted=PaintKit.Muted;
        using(Pen line=new Pen(PaintKit.Line,1))g.DrawRectangle(line,0,0,551,441);
        using(Bitmap logo=Icon.ToBitmap())g.DrawImage(logo,new Rectangle(24,16,28,28));
        PaintKit.Text(g,Lang.Name,62,11,123,37,18,ink,true);
        PaintKit.Fill(g,opt.Paused?PaintKit.Line:PaintKit.Pale,183,18,72,24,12);
        PaintKit.Text(g,opt.Paused?Lang.T("已暂停","Paused"):Lang.T("已启用","Active"),183,18,72,24,12,opt.Paused?muted:green,true,true);
        PaintKit.Fill(g,hover==10?PaintKit.Line:Color.White,405,14,94,34,9);
        PaintKit.Text(g,Lang.T("English","中文 / ZH"),405,14,94,34,14,green,true,true);
        if(hover==0)PaintKit.Fill(g,PaintKit.Line,506,14,34,34,9);
        using(Pen pen=new Pen(muted,1.6f)){g.DrawLine(pen,517,25,529,37);g.DrawLine(pen,529,25,517,37);}
        PaintKit.Fill(g,ink,24,61,504,112,14);
        PaintKit.Text(g,opt.Chord==Keys.None?Lang.T("按住"+opt.KeyName+"，直接拖动","Hold "+opt.Trigger+" and drag anywhere"):Lang.T(opt.Trigger+" 拖动",opt.Trigger+" drag"),43,73,342,34,opt.Trigger.Length>17?15:20,Color.White,true);
        PaintKit.Text(g,opt.Zones?Lang.T("靠哪边就调哪边，中间拖动右下角","Drag the nearest edge or corner."):Lang.T("向右拉宽，向下拉高，斜着拖一起调","Drag right for width, down for height, or both."),44,108,360,23,14,Color.FromArgb(211,230,231));
        PaintKit.Text(g,(opt.Chord&Keys.Shift)==0?Lang.T("滚轮等比缩放     Shift 慢调","Scroll to zoom   ·   Hold Shift for fine drags"):Lang.T("滚轮等比缩放","Scroll to zoom"),44,134,360,22,13,Color.FromArgb(133,226,192));
        PaintKit.Fill(g,Color.FromArgb(63,81,90),387,79,105,66,7);
        PaintKit.Fill(g,Color.FromArgb(193,244,220),401,89,105,66,7);
        PaintKit.Fill(g,green,409,96,4,4,2);PaintKit.Fill(g,green,416,96,4,4,2);
        if(opt.Zones) {
            using(Pen pen=new Pen(Color.FromArgb(105,188,163),1)) {
                for(int j=1;j<3;j++){g.DrawLine(pen,401+j*35,104,401+j*35,153);g.DrawLine(pen,403,103+j*17,504,103+j*17);}
            }
        }
        using(Pen pen=new Pen(green,2.4f)) {
            g.DrawLine(pen,459,115,485,141);g.DrawLine(pen,485,141,485,128);g.DrawLine(pen,485,141,472,141);
            g.DrawLine(pen,459,115,459,128);g.DrawLine(pen,459,115,472,115);
        }
        PaintKit.Fill(g,Color.White,24,185,504,168,14);
        PaintKit.Text(g,Lang.T("触发键","Trigger"),44,199,94,36,14,ink,true);
        PaintKit.Text(g,Lang.T("拖动方式","Drag mode"),44,251,135,36,14,ink,true);
        PaintKit.Text(g,Lang.T("轻点按键","Quick tap"),44,303,135,36,14,ink,true);
        bool simple=opt.Chord==Keys.None;
        Option(g,1,Lang.T("后退 X1","Back X1"),simple&&opt.Button==1);
        Option(g,2,Lang.T("前进 X2","Fwd X2"),simple&&opt.Button==2);
        Option(g,11,Lang.T("中键","Middle"),simple&&opt.Button==Prefs.Middle);
        Option(g,12,Lang.T("自定义…","Custom…"),!simple);
        Option(g,3,Lang.T("统一拖右下角","Bottom right"),!opt.Zones);Option(g,4,Lang.T("按所在区域调边","Nearest edge"),opt.Zones);
        if(Disabled(5))PaintKit.Text(g,Lang.T("松开键盘键后可正常点击","Release the keys for normal clicks"),190,303,325,36,14,muted);
        else {
            Option(g,5,Lang.T("保留","Keep ")+opt.KeyName.Replace("键",""),!opt.NoTap);
            Option(g,6,Lang.T("不执行操作","Do nothing"),opt.NoTap);
        }
        PaintKit.Text(g,Lang.T("保护与启动","More settings"),262,379,122,39,14,hover==13?green:muted,false,true);
        PaintKit.Text(g,opt.Paused?Lang.T("恢复使用","Resume"):Lang.T("暂停使用","Pause"),23,379,106,39,14,hover==7?green:muted,false,true);
        PaintKit.Text(g,Lang.T("撤销上一步","Undo resize"),137,379,115,39,14,history.Available?(hover==8?green:muted):Color.FromArgb(155,166,168),false,true);
        PaintKit.Fill(g,hover==9?Color.FromArgb(0,137,110):green,394,379,134,39,10);
        PaintKit.Text(g,Lang.T("打开练习窗","Try it out"),394,379,134,39,14,Color.White,true,true);
        if(focus>=0)using(Pen pen=new Pen(green,1.5f)) {
            Rectangle r=boxes[focus];r.Inflate(2,2);
            using(GraphicsPath outline=PaintKit.Path(r,10))g.DrawPath(pen,outline);
        }
    }
}
internal sealed class Practice:Form {
    readonly Prefs prefs;
    public void UpdateTitle(){Text=Lang.Name+Lang.T(" · 练习窗"," · Practice");}
    public Practice(Prefs o) {
        prefs=o;UpdateTitle();BackColor=PaintKit.Ink;DoubleBuffered=true;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        float d=Win.Scale;
        MinimumSize=new Size((int)(320*d),(int)(212*d));Size=new Size((int)(590*d),(int)(370*d));
        StartPosition=FormStartPosition.CenterScreen;ResizeRedraw=true;
    }
    protected override void OnPaint(PaintEventArgs e){
        float d=Win.Scale;Graphics g=e.Graphics;PaintKit.Setup(g,d);
        float w=ClientSize.Width/d,h=ClientSize.Height/d;
        if(prefs.Zones)using(Pen pen=new Pen(Color.FromArgb(69,94,106),1)){
            pen.DashStyle=DashStyle.Dash;
            for(int i=1;i<3;i++){g.DrawLine(pen,w*i/3,0,w*i/3,h);g.DrawLine(pen,0,h*i/3,w,h*i/3);}
        }
        PaintKit.Text(g,prefs.Paused?Lang.T("已暂停","Paused"):(Lang.T("在这里按住"+prefs.KeyName+"拖动","Hold X"+prefs.Button+" and drag here")),0,h/2-57,w,35,17,Color.White,true,true);
        Rectangle r=Win.Visible(Handle);
        PaintKit.Text(g,r.Width+" × "+r.Height,0,h/2-20,w,44,30,PaintKit.Pale,true,true);
        PaintKit.Text(g,Lang.T("试试斜着拖，或按住按键滚动滚轮","Try a diagonal drag or the wheel."),0,h/2+28,w,30,13,Color.LightGray,false,true);
    }
}
}
