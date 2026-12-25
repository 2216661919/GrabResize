using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Diagnostics;
namespace Palm {
internal static class Geometry {
    public static int Edges(Rectangle r,Point p,bool zones) {
        if(!zones) return Win.Right|Win.Bottom;
        int x=3*(p.X-r.Left),y=3*(p.Y-r.Top);
        int e=(x<r.Width?Win.Left:x>=2*r.Width?Win.Right:0) |
              (y<r.Height?Win.Top:y>=2*r.Height?Win.Bottom:0);
        return e==0?Win.Right|Win.Bottom:e;
    }
    public static string Arrow(int e) {
        switch(e) {case 1:return "←";case 2:return "→";case 4:return "↑";case 8:return "↓";
            case 5:return "↖";case 6:return "↗";case 9:return "↙";default:return "↘";}
    }
    static int Limit(int n,int min,int max) {return Math.Max(min,Math.Min(n,max));}
    public static Rectangle Stretch(Rectangle r,Rectangle area,Size min,int edges,int dx,int dy) {
        int l=r.Left,t=r.Top,b=r.Bottom,a=r.Right;
        if((edges&Win.Left)!=0) l=Limit(l+dx,Math.Min(area.Left,l),a-Math.Min(min.Width,r.Width));
        if((edges&Win.Right)!=0) a=Limit(a+dx,l+Math.Min(min.Width,r.Width),Math.Max(a,area.Right));
        if((edges&Win.Top)!=0) t=Limit(t+dy,Math.Min(area.Top,t),b-Math.Min(min.Height,r.Height));
        if((edges&Win.Bottom)!=0) b=Limit(b+dy,t+Math.Min(min.Height,r.Height),Math.Max(b,area.Bottom));
        return Rectangle.FromLTRB(l,t,a,b);
    }
    public static Rectangle Zoom(Rectangle r,Rectangle area,Size min,Point anchor,double factor) {
        double max=Math.Min((double)area.Width/r.Width,(double)area.Height/r.Height);
        double lower=Math.Max((double)min.Width/r.Width,(double)min.Height/r.Height);
        factor=Math.Max(Math.Min(1,lower),Math.Min(factor,Math.Max(1,max)));
        if(factor==1) return r;
        int w=(int)Math.Round(r.Width*factor),h=(int)Math.Round(r.Height*factor);
        int x=anchor.X-(int)Math.Round((anchor.X-r.Left)*factor);
        int y=anchor.Y-(int)Math.Round((anchor.Y-r.Top)*factor);
        return new Rectangle(Limit(x,area.Left,area.Right-w),Limit(y,area.Top,area.Bottom-h),w,h);
    }
}
internal sealed class Snapshot {
    public IntPtr H;
    public Rectangle Original;
    public bool Max;
    readonly uint pid,tid;
    public Snapshot(IntPtr h) {
        H=h;tid=Win.GetWindowThreadProcessId(h,out pid);Original=Win.Bounds(h);Max=Win.IsZoomed(h);
    }
    public bool Valid {
        get {uint p; return Win.IsWindowVisible(H) && !Win.IsIconic(H) &&
            Win.GetWindowThreadProcessId(H,out p)==tid && p==pid && !Win.IsHungAppWindow(H);}
    }
    public void Restore() {
        if(!Valid) return;
        if(Max) { if(!Win.IsZoomed(H)) Win.ShowWindow(H,3); }
        else {if(Win.IsZoomed(H)) Win.ShowWindow(H,4);Win.Place(H,Original);}
    }
}
internal sealed class History {
    readonly List<Snapshot> items=new List<Snapshot>();
    public void Add(Snapshot s) {items.Add(s); if(items.Count>16)items.RemoveAt(0);}
    public bool Undo() {
        while(items.Count>0) {
            Snapshot s=items[items.Count-1];items.RemoveAt(items.Count-1);
            if(s.Valid) {s.Restore();return true;}
        }
        return false;
    }
    public bool Available {get{return items.Count!=0;}}
}
internal sealed class Resize {
    readonly Snapshot snap;
    readonly Rectangle area;
    readonly int edges;
    readonly Point anchor;
    readonly Size minimum;
    Rectangle basis,requested;
    readonly Rectangle initial;
    double dx,dy;
    int wheel;
    Point last;
    int marginX,marginY,extraW,extraH;
    bool restored,rolling;
    public bool Changed;
    public string Note;
    public Resize(IntPtr h,Point p,bool zones) {
        snap=new Snapshot(h);
        anchor=last=p;
        area=Screen.FromHandle(h).WorkingArea;
        if(!snap.Valid || !Win.CanSize(h)) {Note=Lang.T("这个窗口不支持调整","Fixed-size window");return;}
        initial=basis=requested=snap.Max?area:Win.Visible(h);
        if(basis.Width<1||basis.Height<1){Note=Lang.T("窗口已关闭","Window closed");return;}
        edges=Geometry.Edges(basis,p,zones);
        if(!snap.Max) Measure(snap.Original,basis);
        Size min=Win.Minimum(h);
        minimum=new Size(Math.Max(40,min.Width-extraW),Math.Max(32,min.Height-extraH));
    }
    void Measure(Rectangle raw,Rectangle visible) {
        marginX=visible.X-raw.X;marginY=visible.Y-raw.Y;
        extraW=raw.Width-visible.Width;extraH=raw.Height-visible.Height;
    }
    public Rectangle Requested {get{return requested;}}
    public void Update(Point p,int scroll,bool fine) {
        if(Note!=null)return;
        if(!snap.Valid) {Note=Lang.T("窗口不可用","Window unavailable");return;}
        double speed=fine?0.2:1;
        dx+=(p.X-last.X)*speed;dy+=(p.Y-last.Y)*speed;last=p;
        Rectangle next;
        if(scroll!=0 || rolling) {
            // Start zooming from the current drag size, not the old bounds.
            if(!rolling) basis=requested;
            rolling=true;
            wheel=Math.Max(-24000,Math.Min(24000,wheel+scroll));
            next=Geometry.Zoom(basis,area,minimum,anchor,Math.Pow(1.05,wheel/120.0));
        } else next=Geometry.Stretch(basis,area,minimum,edges,(int)Math.Round(dx),(int)Math.Round(dy));
        if(next==requested)return;
        if(snap.Max&&!restored) {
            Win.ShowWindow(snap.H,4);
            if(Win.IsZoomed(snap.H)){Note=Lang.T("无法还原这个窗口","Cannot restore window");return;}
            restored=true;
            Rectangle raw=Win.Bounds(snap.H),v=Win.Visible(snap.H);
            if(Math.Abs(raw.Width-v.Width)<80 && Math.Abs(raw.Height-v.Height)<80) Measure(raw,v);
        }
        Rectangle outer=new Rectangle(next.X-marginX,next.Y-marginY,next.Width+extraW,next.Height+extraH);
        if(!Win.Place(snap.H,outer)) {Note=Lang.T("无法调整，请检查窗口权限","Check window permissions");return;}
        Changed=true;requested=next;
    }
    public string Label {
        get {
            if(Note!=null)return Note;
            Rectangle r=requested;
            return (rolling?"×":Geometry.Arrow(edges))+"   "+r.Width+" × "+r.Height;
        }
    }
    public void Finish(History history,bool cancel) {
        if(!Changed && !restored)return;
        if(!restored && requested==initial)return;
        if(cancel)snap.Restore();
        else history.Add(snap);
    }
}
}
