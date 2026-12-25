using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Palm {
// Reuse a recognized legacy shortcut only after the user explicitly chooses to switch.
internal sealed class Startup {
    readonly string link,exe;
    public bool Enabled,Previous;
    public Startup(string folder,string program) {
        exe=program;
        string prior=Path.Combine(folder,"随手调窗.lnk");
        link=Path.Combine(folder,"GrabResize.lnk");
        if(File.Exists(prior)){
            if(File.Exists(link))throw new IOException();
            link=prior;
        }
        Inspect();
    }
    string Shortcut(bool save) {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
        try {
            dynamic item=shell.CreateShortcut(link);
            try {
                if(save){
                    item.TargetPath=exe;
                    item.Arguments="--tray";
                    item.WorkingDirectory=Path.GetDirectoryName(exe);
                    item.IconLocation=exe+",0";
                    item.Save();
                }
                string target=item.TargetPath;
                string args=item.Arguments;
                if(!string.IsNullOrEmpty(args)&&args.Trim()!="--tray")throw new IOException();
                return target;
            } finally {Marshal.FinalReleaseComObject(item);}
        } finally {Marshal.FinalReleaseComObject(shell);}
    }
    void Inspect() {
        Enabled=Previous=false;
        if(!File.Exists(link))return;
        string target=Shortcut(false);
        if(string.Equals(exe,target,StringComparison.OrdinalIgnoreCase))Enabled=true;
        else if(string.Equals(Path.GetFileName(target),"GrabResize.exe",StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(target)=="随手调窗.exe")Previous=true;
        else throw new IOException();
    }
    public void Set(bool enable) {
        bool hadPrevious=Previous;
        Inspect();
        if(Previous&&!hadPrevious)throw new IOException();
        if(enable)Shortcut(true);
        else if(Enabled||Previous)File.Delete(link);
        Inspect();
        if(Enabled!=enable || Previous)throw new IOException();
    }
}

internal class DialogBase:Form {
    protected readonly float d=Win.Scale;
    protected int U(int n){return (int)Math.Round(n*d);}
    protected static string T(string zh,string en){return Lang.T(zh,en);}
    public DialogBase(string title,int height){
        Text=title;BackColor=Color.White;ForeColor=PaintKit.Ink;
        StartPosition=FormStartPosition.CenterParent;
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;
        ShowInTaskbar=false;ShowIcon=false;MaximizeBox=MinimizeBox=false;
        ClientSize=new Size(U(480),U(height));
        Font=new Font(T("Microsoft YaHei UI","Segoe UI"),14*d,GraphicsUnit.Pixel);
    }
    protected TControl Add<TControl>(TControl c,int x,int y,int w,int h) where TControl:Control {
        c.SetBounds(U(x),U(y),U(w),U(h));Controls.Add(c);return c;
    }
    protected Label Info(string text,int y,int height,bool title=false){
        var label=Add(new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft,ForeColor=title?PaintKit.Ink:PaintKit.Muted},24,y,432,height);
        if(title)label.Font=new Font(Font.FontFamily,16*d,FontStyle.Bold,GraphicsUnit.Pixel);
        return label;
    }
    protected Button ActionButton(string text,int x,int y,int width,bool primary=false){
        Button b=Add(new Button{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
            BackColor=primary?PaintKit.Green:PaintKit.Paper,ForeColor=primary?Color.White:PaintKit.Ink},x,y,width,36);
        b.FlatAppearance.BorderSize=0;
        return b;
    }
    protected void Footer(int y){
        Button cancel=ActionButton(T("取消","Cancel"),234,y,102);
        cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
        Button save=ActionButton(T("保存","Save"),348,y,108,true);
        save.Click+=delegate{if(Commit())DialogResult=DialogResult.OK;};
        AcceptButton=save;
    }
    protected virtual bool Commit(){return true;}
}

internal sealed class BindingDialog:DialogBase {
    readonly Prefs prefs;
    readonly ComboBox mouse;
    readonly TextBox capture;
    Keys chord;
    public BindingDialog(Prefs p):base(T("自定义按键","Custom gesture"),296){
        prefs=p;
        Info(T("按住快捷键，再用鼠标拖动","Hold a key, then drag with a mouse button"),15,32,true);
        Info(T("点左框录入按键，右侧选择鼠标键。\r\n可用 Ctrl、Shift、Alt 搭配字母、数字、空格或 F1–F24。","Click the left field and press Ctrl, Shift, Alt, letters, digits, Space or F1–F24. Select a mouse button on the right."),51,52);
        capture=Add(new TextBox{ReadOnly=true,BackColor=PaintKit.Paper,BorderStyle=BorderStyle.FixedSingle,ShortcutsEnabled=false},24,119,212,32);
        capture.Font=new Font(Font.FontFamily,16*d,GraphicsUnit.Pixel);
        capture.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.KeyCode==Keys.Escape||e.KeyCode==Keys.Tab||e.KeyCode==Keys.Enter)return;
            e.SuppressKeyPress=true;
            Keys k=e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.Menu?e.Modifiers:e.KeyData;
            if(Prefs.ValidChord(k))SetChord(k);
        };
        Add(new Label{Text="+",TextAlign=ContentAlignment.MiddleCenter},236,117,35,30);
        mouse=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},272,119,184,32);
        mouse.Items.AddRange(new object[]{Prefs.ButtonName(1)+"  X1",Prefs.ButtonName(2)+"  X2",
            T("中键（滚轮）","Middle"),T("鼠标左键","Left button"),T("鼠标右键","Right button")});
        SetChord(p.Chord==Keys.None?Keys.Alt:p.Chord);
        mouse.SelectedIndex=p.Chord==Keys.None?3:p.Button-1;
        Info(T("按键仍会传给当前应用，请避开常用快捷键。\r\n绑定左键或右键后，松开快捷键即可正常点击。","Keys still reach the active app. Avoid its shortcuts. Left and right combos only resize. Release the keys for normal clicks."),158,60);
        Footer(238);
    }
    internal void SetChord(Keys k){chord=k;capture.Text=Prefs.FormatKeys(k);capture.SelectAll();}
    protected override bool Commit(){
        if(!Prefs.ValidChord(chord)||mouse.SelectedIndex<0)return false;
        prefs.Button=mouse.SelectedIndex+1;prefs.Chord=chord;
        return true;
    }
}
internal sealed class OptionsDialog:DialogBase {
    readonly Prefs prefs;
    readonly CheckBox full,login;
    readonly TextBox names;
    readonly Startup startup;
    public OptionsDialog(Prefs p,string folder):base(T("保护与启动","Exclusions and startup"),472) {
        prefs=p;
        full=Add(new CheckBox{Checked=p.SkipFullscreen,Text=T("全屏游戏或应用中自动暂停","Pause in full-screen games and apps")},24,14,432,32);
        login=Add(new CheckBox{Text=T("登录 Windows 时在托盘启动","Start in the tray at Windows sign-in")},24,51,432,32);
        string note=T("仅当前用户生效。","Applies to this Windows account.");
        try {
            startup=new Startup(folder,Application.ExecutablePath);
            login.Checked=startup.Enabled;
            if(startup.Previous)note=T("检测到旧版启动项。勾选后将改用本版本，不勾选则保留原样。","An older shortcut exists. Check to switch to this copy or leave it unchecked to keep the old one.");
        }catch(Exception){
            startup=null;login.Enabled=false;
            note=T("无法识别启动项，请检查 shell:startup 文件夹。","Cannot manage shortcuts. Check the shell:startup folder.");
        }
        Info(note,83,47);
        Info(T("应用黑名单","Excluded apps"),144,32,true);
        Info(T("每行一个程序名，如 game.exe。前台或鼠标下的应用命中时，调窗手势自动停用。删掉对应行即可恢复。","One name per line, e.g. game.exe. Gestures are off if a listed app is active or under the pointer. Delete a line to restore."),179,53);
        names=Add(new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,WordWrap=false,AcceptsReturn=true,
            BackColor=PaintKit.Paper,BorderStyle=BorderStyle.FixedSingle},24,242,432,144);
        names.Lines=new List<string>(p.Excluded).ToArray();
        Button open=ActionButton(T("从运行中选择","Open apps"),24,414,116);
        open.Click+=delegate{
            var list=new ContextMenuStrip{ShowImageMargin=false};
            foreach(string name in Win.OpenApps()){
                string item=name;
                list.Items.Add(name.Replace("&","&&"),null,delegate{Append(item);});
            }
            if(list.Items.Count==0)list.Items.Add(T("未找到其他窗口","No other windows")).Enabled=false;
            list.Closed+=delegate{BeginInvoke((Action)delegate{list.Dispose();});};
            list.Show(open,new Point(0,open.Height));
        };
        ActionButton(T("浏览…","Browse…"),146,414,80).Click+=delegate{
            using(var picker=new OpenFileDialog{Filter=T("应用程序","Applications")+" (*.exe)|*.exe",Multiselect=true,RestoreDirectory=true}){
                if(picker.ShowDialog(this)==DialogResult.OK)foreach(string file in picker.FileNames)
                    Append(Path.GetFileName(file));
            }
        };
        Footer(414);
    }
    internal void Append(string name){
        foreach(string line in names.Lines)
            if(string.Equals(Prefs.Normalize(line),name,StringComparison.OrdinalIgnoreCase))return;
        names.AppendText((names.TextLength==0?"":Environment.NewLine)+name);
    }
    protected override bool Commit(){
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string s in names.Lines){
            if(string.IsNullOrWhiteSpace(s))continue;
            string item=Prefs.Normalize(s);
            if(item==null){MessageBox.Show(this,T("请只填程序文件名，不带路径或通配符。","Enter executable names without paths or wildcards."));return false;}
            result.Add(item);
        }
        try {
            if(startup!=null && startup.Enabled!=login.Checked)startup.Set(login.Checked);
        } catch(Exception) {
            MessageBox.Show(this,T("设置启动项失败，请检查启动文件夹。","Could not update the startup shortcut."));return false;
        }
        prefs.Excluded=result;prefs.SkipFullscreen=full.Checked;
        return true;
    }
}
}
