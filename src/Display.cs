using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace StockWatch {
    partial class Widget {
        const int ExStyle=-20, TransparentStyle=0x20, NoActivate=0x08000000, LayeredStyle=0x80000;
        const int HotKeyId=0x512, WmHotKey=0x312;
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr hwnd,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW",SetLastError=true)] static extern int SetStyle(IntPtr hwnd,int index,int value);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point point);
        int transparency;
        bool clickThrough,hotkey;
        IntPtr hwnd;
        Forms.ToolStripMenuItem passItem;
        readonly DispatcherTimer persist=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};

        void InitDisplayControls() {
            Opacity=1-transparency/100.0;
            ShowActivated=!clickThrough && !checking;
            persist.Tick+=(o,e)=>{persist.Stop();Save();};
            SourceInitialized+=(o,e)=>{
                hwnd=new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(hwnd).AddHook(KeyMessage);
                // Ctrl + Alt + F10, without key repeat
                hotkey=RegisterHotKey(hwnd,HotKeyId,0x4003,(uint)Forms.Keys.F10);
                ApplyInputMode();
            };
            Closing+=(o,e)=>{
                if(hotkey)UnregisterHotKey(hwnd,HotKeyId);
                if(persist.IsEnabled){persist.Stop();Save();}
            };
        }
        IntPtr KeyMessage(IntPtr h,int message,IntPtr wParam,IntPtr lParam,ref bool handled) {
            if(message==WmHotKey && wParam.ToInt32()==HotKeyId) {
                handled=true;
                Dispatcher.BeginInvoke(new Action(()=>{ToggleInput();if(!IsVisible)Present();}));
            }
            return IntPtr.Zero;
        }
        void ApplyInputMode() {
            int style=GetStyle(hwnd,ExStyle);
            int flags=TransparentStyle|NoActivate;
            int target=clickThrough ? style|flags : style&~flags;
            if(style!=target)SetStyle(hwnd,ExStyle,target);
            if((GetStyle(hwnd,ExStyle)&flags)!=(target&flags)) {
                clickThrough=(GetStyle(hwnd,ExStyle)&TransparentStyle)!=0;
                if(checking)throw new InvalidOperationException("Window style was not updated");
                MessageBox.Show("窗口未能切换鼠标穿透，请退出并重新打开插件。","看盘猫");
            }
            ShowActivated=!clickThrough && !checking;
            if(tray!=null)tray.Text=clickThrough?"看盘猫 · 鼠标穿透中，右键可关闭":"看盘猫 · 单击显示或隐藏";
            if(passItem!=null && !passItem.IsDisposed)passItem.Checked=clickThrough;
        }
        void ToggleInput() {
            if(!clickThrough && editing)Home();
            clickThrough=!clickThrough;
            ApplyInputMode();
            Save();
            if(!checking && clickThrough && tray!=null) {
                tray.ShowBalloonTip(3000,"鼠标穿透已开启",
                    (hotkey?"按 Ctrl + Alt + F10，或":"")+"右键托盘图标取消「鼠标穿透」。",Forms.ToolTipIcon.Info);
            }
        }
        void Unlock() {if(clickThrough)ToggleInput();}
        void AddDisplayControls(Forms.ContextMenuStrip m) {
            m.Items.Add(new Forms.ToolStripSeparator());
            passItem=new Forms.ToolStripMenuItem("鼠标穿透"){Checked=clickThrough,ShortcutKeyDisplayString=hotkey?"Ctrl+Alt+F10":""};
            passItem.Click+=(o,e)=>ToggleInput();
            m.Items.Add(passItem);
            var label=new Forms.ToolStripLabel("透明度  "+transparency+"%"){Alignment=Forms.ToolStripItemAlignment.Left};
            m.Items.Add(label);
            var slider=new Forms.TrackBar{Minimum=0,Maximum=90,SmallChange=1,LargeChange=10,TickFrequency=10,
                AutoSize=false,Width=175,Height=32,Value=transparency,AccessibleName="窗口透明度",BackColor=System.Drawing.SystemColors.Menu};
            slider.ValueChanged+=(o,e)=>{
                transparency=slider.Value;
                Opacity=1-transparency/100.0;
                label.Text="透明度  "+transparency+"%";
                persist.Stop();persist.Start();
            };
            var host=new Forms.ToolStripControlHost(slider){AutoSize=false,Width=175,Height=32,Margin=new Forms.Padding(25,0,8,4)};
            m.Items.Add(host);
            m.Items.Add(new Forms.ToolStripSeparator());
        }
    }
}
