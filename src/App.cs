using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Reflection;
using System.Runtime.InteropServices;
[assembly: AssemblyTitle("GrabResize")]
[assembly: AssemblyDescription("Resize windows with a mouse gesture")]
[assembly: AssemblyVersion("1.2.0.0")]
namespace Palm {
internal sealed class Dispatcher:Control {
    public static readonly uint Open=Win.RegisterWindowMessage("PalmResize.Show.96B0C20F");
    public Action Opened;
    public Dispatcher() {CreateHandle();}
    protected override CreateParams CreateParams {get{CreateParams p=base.CreateParams;p.Parent=(IntPtr)(-3);p.Caption="PalmResize.96B0C20F";return p;}}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    public static void SendOpen() {
        IntPtr h=FindWindowEx((IntPtr)(-3),IntPtr.Zero,null,"PalmResize.96B0C20F");
        if(h!=IntPtr.Zero)Win.PostMessage(h,Open,IntPtr.Zero,IntPtr.Zero);
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==Open && Opened!=null){Opened();return;}base.WndProc(ref m);
    }
}
internal sealed class Tray:ApplicationContext {
    readonly Prefs prefs=new Prefs();
    readonly History history=new History();
    readonly Dispatcher control=new Dispatcher();
    readonly Hint hint=new Hint();
    readonly Controller controller;
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly ToolStripMenuItem undo=new ToolStripMenuItem(),pause=new ToolStripMenuItem();
    readonly ToolStripItem settings,practiceItem,quit;
    PanelWindow panel;
    Practice practice;
    public Tray(bool quiet) {
        controller=new Controller(control,prefs,history,hint.Present,hint.Hide,delegate(int b){Win.Tap(b);});
        controller.Resized+=delegate{if(panel!=null&&!panel.IsDisposed)panel.Invalidate();};
        controller.Install();
        control.Opened=Open;
        tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        menu.ShowImageMargin=false;
        settings=menu.Items.Add("",null,delegate{Open();});
        practiceItem=menu.Items.Add("",null,delegate{Try();});
        menu.Items.Add(undo);undo.Click+=delegate{Undo();};
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(pause);pause.Click+=delegate{prefs.Paused=!prefs.Paused;Refresh();};
        quit=menu.Items.Add("",null,delegate{ExitThread();});
        menu.Opening+=delegate{undo.Enabled=history.Available;};
        tray.ContextMenuStrip=menu;
        tray.MouseClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left)Open();};
        Refresh();tray.Visible=true;
        if(!quiet)Open();
    }
    void Refresh() {
        settings.Text=Lang.T("随手调窗设置","Settings");
        practiceItem.Text=Lang.T("打开练习窗","Practice");
        quit.Text=Lang.T("退出随手调窗","Quit GrabResize");
        undo.Text=Lang.T("撤销上一步","Undo resize");
        pause.Text=prefs.Paused?Lang.T("恢复使用","Resume"):Lang.T("暂停使用","Pause");
        tray.Text=Lang.Name+" · "+(prefs.Paused?Lang.T("已暂停","Paused"):Lang.T("按住 "+prefs.Trigger+" 拖动","Hold "+prefs.Trigger+" and drag"));
        if(panel!=null&&!panel.IsDisposed){panel.UpdateTitle();panel.Invalidate();}
        if(practice!=null&&!practice.IsDisposed){practice.UpdateTitle();practice.Invalidate();}
    }
    void Undo(){history.Undo();Refresh();}
    void Save(){Refresh();if(!prefs.Save())tray.ShowBalloonTip(3000,Lang.Name,Lang.T("本次设置已生效，写入配置文件失败。","Settings applied but could not be saved."),ToolTipIcon.Warning);}
    void Open(){
        if(panel==null||panel.IsDisposed)panel=new PanelWindow(prefs,Save,Undo,Try,history);
        panel.Show();panel.Activate();panel.Invalidate();
    }
    void Try(){
        if(practice==null||practice.IsDisposed)practice=new Practice(prefs);
        if(practice.WindowState==FormWindowState.Minimized)practice.WindowState=FormWindowState.Normal;
        practice.Show();practice.Activate();
    }
    protected override void ExitThreadCore() {
        controller.Dispose();tray.Visible=false;tray.Dispose();menu.Dispose();
        if(panel!=null)panel.Dispose();if(practice!=null)practice.Dispose();
        hint.Dispose();control.Dispose();base.ExitThreadCore();
    }
}
internal static class Program {
    [STAThread]
    static int Main(string[] args) {
        Win.SetProcessDpiAwarenessContext((IntPtr)(-4));
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool owns;
        using(Mutex m=new Mutex(true,@"Local\PalmResize.96B0C20F",out owns)) {
            bool quiet=Array.IndexOf(args,"--tray")>=0;
            if(!owns){if(!quiet)Dispatcher.SendOpen();return 0;}
            try {using(Tray app=new Tray(quiet))Application.Run(app);}
            catch(Exception e){if(!quiet)MessageBox.Show(e.Message,Lang.Name);return 1;}
            finally{m.ReleaseMutex();}
        }
        return 0;
    }
}
}
