using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using IOPath=System.IO.Path;
using Path=System.Windows.Shapes.Path;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

namespace StockWatch {
    partial class Widget : Window {
        const string Bg="#111820", Panel="#1C2632", Line="#283441", Text="#F2F6FB", Soft="#A1B0C1", Muted="#899CB1",
            Mint="#57E0CC", Up="#FF7079", Down="#43D5A1", Hover="#253343";
        static readonly Dictionary<string,Brush> colors = new Dictionary<string,Brush>();
        static Brush Ink(string value) {
            value=Tint(value);
            if(!colors.ContainsKey(value)) {
                var b=(SolidColorBrush)new BrushConverter().ConvertFromString(value);
                b.Freeze(); colors.Add(value,b);
            }
            return colors[value];
        }
        static TextBlock T(string s,double size,string color=Text,bool bold=false,bool number=false) {
            return new TextBlock{Text=s,FontSize=size,Foreground=Ink(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                FontFamily=new FontFamily(number?"Segoe UI, Microsoft YaHei UI":"Microsoft YaHei UI, Segoe UI"),
                VerticalAlignment=V.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
        }
        static Grid G(double height,params double[] widths) {
            Grid g=new Grid{Height=height};
            foreach(var w in widths) g.ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?new GridLength(1,GridUnitType.Star):new GridLength(w)});
            return g;
        }
        static U Add<U>(System.Windows.Controls.Panel parent,U item,int column=0) where U:FrameworkElement {
            Grid.SetColumn(item,column); parent.Children.Add(item); return item;
        }
        static Border Box(UIElement child,string color,double radius) {
            return new Border{Child=child,Background=Ink(color),CornerRadius=new CornerRadius(radius)};
        }
        static Border Act(UIElement child,string hint,Action click,string color="Transparent",string over=Hover) {
            var b=Box(child,color,6);
            b.Cursor=Cursors.Hand;
            if(hint!="") b.ToolTip=hint;
            b.MouseEnter+=(o,e)=>b.Background=Ink(over);
            b.MouseLeave+=(o,e)=>b.Background=Ink(color);
            b.MouseLeftButtonDown+=(o,e)=>e.Handled=true;
            b.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;click();};
            return b;
        }
        static Border Button(string s,Action click,bool high=false) {
            var t=T(s,12,high?Bg:Soft,true); t.HorizontalAlignment=H.Center;
            var b=Act(t,"",click,high?Mint:Panel,high?"#8DF1E0":Hover);
            b.Height=29; return b;
        }
        const string Plus="M4,10 L16,10 M10,4 L10,16", Pin="M7,3 L16,3 15,5 14,6 14,10 17,13 4,13 7,10 7,6 6,5 5,3 Z M10.5,13 L10.5,18",
             Dots="M4,10 L4.1,10 M10,10 L10.1,10 M16,10 L16.1,10", Minus="M4,10 L16,10",
             Back="M10,4 L4,10 10,16 M4,10 L17,10", Cross="M5,5 L15,15 M5,15 L15,5",
             Refresh="M16,8 A6.4,6.4 0 1 0 16,13 M16,3 L16,8 11,8", Arrow="M5,11 L10,6 15,11 M10,6 L10,16";
        static new Border Icon(string path,string hint,Action click,string color=Soft) {
            var canvas=new Canvas{Width=20,Height=20,HorizontalAlignment=H.Center,VerticalAlignment=V.Center};
            var p=new Path{Data=Geometry.Parse(path),Stroke=Ink(color),StrokeThickness=path==Dots?3.1:1.55,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
            if(path==Pin) p.RenderTransform=new RotateTransform(32,10,10);
            Add(canvas,p);
            var b=Act(canvas,hint,click); b.Width=b.Height=28;
            return b;
        }
        static string Tone(Quote q) {return q==null || q.Price<=0 || q.Previous<=0 || Math.Abs(q.Percent)<0.005?Soft:q.Percent>0?Up:Down;}
        static StackPanel Duo(string name,string code) {
            var a=new StackPanel{VerticalAlignment=V.Center};
            Add(a,T(name,13.5,Text,true)).ToolTip=name;
            Add(a,T(code.ToUpperInvariant(),10.5,Muted,false,true)).Margin=new Thickness(0,1,0,0);
            return a;
        }
        static void Rule(StackPanel body) {Add(body,new Border{Height=1,Background=Ink(Line)});}
        static readonly string Dir=AppDomain.CurrentDomain.BaseDirectory;
        string Config=IOPath.Combine(Dir,"自选设置.ini");
        readonly StackPanel body=new StackPanel();
        readonly Dictionary<string,Quote> quotes=new Dictionary<string,Quote>();
        readonly Dictionary<string,Series> lines=new Dictionary<string,Series>();
        readonly Dictionary<string,DateTime> lastMinute=new Dictionary<string,DateTime>();
        readonly HashSet<string> fetching=new HashSet<string>();
        readonly HashSet<string> unavailable=new HashSet<string>();
        readonly SemaphoreSlim limit=new SemaphoreSlim(3);
        List<string> codes=new List<string>{"sh600519","sz300750","sz002594","sz000001"};
        int seconds=5, findVersion=0;
        double scroll;
        bool busy,again,compact,failed,loading=true,anchored=true,editing,checking;
        string detail;
        Forms.NotifyIcon tray;
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly DispatcherTimer restore=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
        static EventWaitHandle signal;
        Quote Get(string code) {Quote q; quotes.TryGetValue(code,out q); return q;}
        string[] AllCodes() {return Market.Indexes.Concat(codes).Distinct().ToArray();}
        void LoadConfig() {
            Topmost=true;
            try {
                if(!File.Exists(Config)) return;
                foreach(var l in File.ReadAllLines(Config)) {
                    var kv=l.Split('='); if(kv.Length!=2) continue;

                    int n;
                    if(kv[0]=="skin" && int.TryParse(kv[1],out n) && n>=0 && n<3) theme=n;
                    if(kv[0]=="cat" && int.TryParse(kv[1],out n) && n>=0 && n<3) cat=n;
                    if(kv[0]=="showCat")showCat=kv[1]=="1";
                    if(kv[0]=="showIndex")showIndex=kv[1]=="1";
                    if(kv[0]=="codes") codes=kv[1].Split(',').Where(Market.IsCode).Distinct().Take(50).ToList();
                    if(kv[0]=="seconds" && int.TryParse(kv[1],out n) && new[]{3,5,10,30,60}.Contains(n)) seconds=n;
                    if(kv[0]=="pin") Topmost=kv[1]=="1";
                    if(kv[0]=="compact") compact=kv[1]=="1";
                    if(kv[0]=="transparency" && int.TryParse(kv[1],out n)) transparency=Math.Max(0,Math.Min(90,n));
                    if(kv[0]=="clickThrough") clickThrough=kv[1]=="1";
                }

            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        void Save() {
            try {
                var tmp=Config+".tmp";
                File.WriteAllLines(tmp,new[]{"codes="+string.Join(",",codes),"seconds="+seconds,"pin="+(Topmost?"1":"0"),"compact="+(compact?"1":"0"),
                    "transparency="+transparency,"clickThrough="+(clickThrough?"1":"0"),
                    "skin="+theme,"cat="+cat,"showCat="+(showCat?1:0),"showIndex="+(showIndex?1:0)});
                if(File.Exists(Config)) File.Replace(tmp,Config,null); else File.Move(tmp,Config);
            } catch(Exception ex) {if(checking)throw;MessageBox.Show("无法保存设置，请检查文件夹写入权限。\n"+ex.Message,"看盘猫");}
        }
        void Dock() {
            var a=SystemParameters.WorkArea;
            if(anchored){Left=a.Right-Width-12;Top=a.Bottom-ActualHeight-12;}
            Left=Math.Max(a.Left,Math.Min(a.Right-Width,Left));
            Top=Math.Max(a.Top,Math.Min(a.Bottom-ActualHeight,Top));
        }
        void Present() {
            if(!IsVisible) Show();
            Dock(); if(!clickThrough) Activate(); UpdateQuotes();
        }
        void ToggleCompact(){compact=!compact;Save();Home();}
        void TogglePin(){Topmost=!Topmost;Save();Home();}
        void Home() {editing=false;findVersion++;detail=null;Draw();}
        Forms.ContextMenuStrip BuildSettings() {
            var m=new Forms.ContextMenuStrip{ShowImageMargin=true,Font=new System.Drawing.Font("Microsoft YaHei UI",9)};
            m.Items.Add("添加股票",null,(o,e)=>{Unlock();Present();Manage();});

            m.Items.Add("看盘猫与外观",null,(o,e)=>{Unlock();Present();Customize();});
            var pin=m.Items.Add("窗口置顶",null,(o,e)=>TogglePin()) as Forms.ToolStripMenuItem;
            pin.Checked=Topmost;
            var small=m.Items.Add("精简模式",null,(o,e)=>ToggleCompact()) as Forms.ToolStripMenuItem;
            small.Checked=compact;
            AddDisplayControls(m);
            var speed=new Forms.ToolStripMenuItem("刷新间隔");
            foreach(int n in new[]{3,5,10,30,60}) {
                var item=new Forms.ToolStripMenuItem(n+" 秒"){Checked=seconds==n};
                item.Click+=(o,e)=>{seconds=n;timer.Interval=TimeSpan.FromSeconds(n);Save();Draw();UpdateQuotes();};
                speed.DropDownItems.Add(item);
            }
            m.Items.Add(speed);
            m.Items.Add("回到右下角",null,(o,e)=>{anchored=true;Present();});
            m.Items.Add(IsVisible?"隐藏到托盘":"显示窗口",null,(o,e)=>{if(IsVisible) Hide(); else Present();});
            m.Items.Add(new Forms.ToolStripSeparator());
            m.Items.Add("退出",null,(o,e)=>Close());
            m.Closed+=(o,e)=>Dispatcher.BeginInvoke(new Action(()=>m.Dispose()));
            return m;
        }
        void OpenSettings() {
            var m=BuildSettings();
            m.Show(Forms.Cursor.Position,Forms.ToolStripDropDownDirection.AboveLeft);
        }
        public Widget(bool test) {
            checking=test;
            if(test) Config=IOPath.Combine(Dir,"check-settings.ini");else LoadConfig();
            Title="看盘猫"; Width=362; SizeToContent=SizeToContent.Height;
            WindowStyle=WindowStyle.None; AllowsTransparency=true; Background=Brushes.Transparent;
            ResizeMode=ResizeMode.NoResize; ShowInTaskbar=false; UseLayoutRounding=true; SnapsToDevicePixels=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            var outer=Box(body,Bg,16);outer.Padding=new Thickness(13,6,13,5);
            outer.BorderThickness=new Thickness(1);outer.BorderBrush=Ink("#354351");
            Content=outer; SetSurface(); SizeChanged+=(o,e)=>Dock();
            PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape){if(editing||detail!=null)Home();else Hide();}
                if(e.Key==Key.F5)UpdateQuotes();};
            MouseRightButtonUp+=(o,e)=>{if(!editing)OpenSettings();};
            timer.Interval=TimeSpan.FromSeconds(seconds);timer.Tick+=(o,e)=>{if(IsVisible)UpdateQuotes();};
            if(!test) {
                SystemParameters.StaticPropertyChanged+=(o,e)=>{if(e.PropertyName=="WorkArea")Dock();};
                tray=new Forms.NotifyIcon {Icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),Text="看盘猫 · 单击显示或隐藏",Visible=true};
                tray.MouseClick+=(o,e)=>{if(e.Button==Forms.MouseButtons.Right)OpenSettings();else if(IsVisible)Hide();else Present();};
                InitDisplayControls();
                restore.Tick+=(o,e)=>{if(signal.WaitOne(0)){Unlock();Present();}};restore.Start();
                Closed+=(o,e)=>{timer.Stop();restore.Stop();tray.Visible=false;tray.Dispose();};
                Loaded+=(o,e)=>{Dock();timer.Start();UpdateQuotes();};
            }
            Draw();
        }
        async void UpdateQuotes() {
            if(busy){again=true;return;}
            busy=true;
            var ids=AllCodes();
            var data=new List<Quote>();
            try {data=await Task.Run(()=>Market.Quotes(ids));}catch(Exception){}
            failed=data.Count==0;loading=false;
            unavailable.Clear();
            foreach(string s in ids) unavailable.Add(s);
            foreach(var q in data) {
                if(Get(q.Code)==null || Get(q.Code).Stamp<=q.Stamp) {
                    quotes[q.Code]=q;unavailable.Remove(q.Code);
                }
            }
            busy=false;
            Draw();
            foreach(var id in codes.Take(10).ToArray()) if(!compact) LoadLine(id);
            if(detail!=null)LoadLine(detail);
            if(again){again=false;UpdateQuotes();}
        }
        async void LoadLine(string id) {
            if(checking || Get(id)==null || fetching.Contains(id))return;
            DateTime t;
            if(lastMinute.TryGetValue(id,out t) && (DateTime.UtcNow-t).TotalSeconds<60)return;
            fetching.Add(id);
            await limit.WaitAsync();
            Series line=null;
            try{line=await Task.Run(()=>Market.Minutes(id));}catch(Exception){}
            finally{limit.Release();fetching.Remove(id);lastMinute[id]=DateTime.UtcNow;}
            if(line!=null && codes.Contains(id)){lines[id]=line;Draw();}
        }
        void HandleDrag(Grid bar,bool allowCompact){
            bar.Background=Brushes.Transparent;
            bar.MouseLeftButtonDown+=(o,e)=>{
                if(e.ClickCount==2 && allowCompact)ToggleCompact();
                else if(e.LeftButton==MouseButtonState.Pressed){anchored=false;DragMove();Dock();}
            };
        }
        void Header(string title){
            var h=Add(body,G(42,33,0,28));
            HandleDrag(h,false);
            Add(h,Icon(Back,"返回自选",Home,Mint));
            Add(h,T(title,15,Text,true),1);
            Add(h,Icon(Cross,"返回自选",Home),2);
        }
        Grid Toolbar(){
            var h=G(28,0,32,32,32,32,28);
            HandleDrag(h,true);
            var handle=Add(h,T(showCat?Cats[cat]:"",13,Mint,true));
            handle.Margin=new Thickness(4,0,0,0);
            h.ToolTip=QuoteStatus()+"\n拖动移动窗口，双击切换精简模式";
            Add(h,Icon(Plus,"添加股票",Manage,Mint),1);
            Add(h,Icon("M7,3 Q10,8 13,3 L18,6 16,10 14,9 14,17 6,17 6,9 4,10 2,6 Z","看盘猫与外观",Customize),2);
            Add(h,Icon(Pin,Topmost?"取消置顶":"置顶",TogglePin,Topmost?Mint:Soft),3);
            Add(h,Icon(Minus,"隐藏到系统托盘",Hide),4);
            Add(h,Icon(Dots,"更多设置",OpenSettings),5);
            return h;
        }
        static string Info(Quote q) {
            return q==null?"暂无行情":q.Name+"  "+q.Code.ToUpperInvariant()+"\n今开  "+q.Format(q.Open)+"     昨收  "+q.Format(q.Previous)
                +"\n最高  "+q.Format(q.High)+"     最低  "+q.Format(q.Low)+"\n"+q.Source+"  "+q.Stamp.ToString("MM-dd HH:mm:ss");
        }
        void IndexPanel() {
            var g=G(76,0,0,0);
            Add(body,Box(g,Panel,10)).Margin=new Thickness(0,3,0,6);
            for(int i=0;i<3;i++) {
                string id=Market.Indexes[i];var q=Get(id);
                var a=Add(g,new StackPanel{VerticalAlignment=V.Center,HorizontalAlignment=H.Center,ToolTip=Info(q)},i);
                Add(a,T(Market.Labels[i],11.5,Soft)).HorizontalAlignment=H.Center;
                var p=Add(a,T(q==null?"—":q.Format(q.Price),17,Tone(q),true,true));
                p.HorizontalAlignment=H.Center;p.Margin=new Thickness(0,1,0,0);
                Add(a,T(q==null?"—":q.Change,12,Tone(q),true,true)).HorizontalAlignment=H.Center;
                if(i>0)Add(g,new Border{Background=Ink("#344150"),Width=1,Height=42,HorizontalAlignment=H.Left},i);
                if(unavailable.Contains(id))a.Opacity=0.5;
            }
        }
        FrameworkElement Chart(string id,double width,double height) {
            var c=new Canvas{Height=height,Width=width,VerticalAlignment=V.Center,ClipToBounds=true};
            Series s;var q=Get(id);
            if(q==null || !lines.TryGetValue(id,out s) || s.Day!=q.Stamp.ToString("yyyyMMdd") || s.Values.Count<2) {
                Add(c,new Line{X2=width,Y1=height/2,Y2=height/2,Stroke=Ink("#445060"),StrokeDashArray=new DoubleCollection{2,3}});
                return c;
            }
            var v=new List<double>(s.Values);
            if(q.Price>0) v[v.Count-1]=q.Price;
            double min=v.Min(),range=Math.Max(0.00001,v.Max()-min);
            string tone=Tone(q);
            var points=new PointCollection();
            for(int i=0;i<v.Count;i++) points.Add(new Point(1+i*(width-2)/(v.Count-1),range<0.0001?height/2:3+(height-6)*(1-(v[i]-min)/range)));
            var area=points.Clone();area.Add(new Point(width,height));area.Add(new Point(0,height));
            var col=((SolidColorBrush)Ink(tone)).Color;
            Add(c,new Polygon{Points=area,Fill=new LinearGradientBrush(Color.FromArgb(55,col.R,col.G,col.B),Color.FromArgb(0,col.R,col.G,col.B),90)});
            Add(c,new Polyline{Points=points,Stroke=Ink(tone),StrokeThickness=width>100?1.55:1.1,StrokeLineJoin=PenLineJoin.Round});
            return c;
        }
        void Draw() {
            if(editing || catHeld)return;
            body.Children.Clear();
            if(detail!=null){Detail();return;}

            if(showCat) Companion();else Add(body,Toolbar());
            if(!compact && showIndex)IndexPanel();
            if(codes.Count==0) {
                Add(body,Button("＋  添加第一只自选股",Manage,true)).Margin=new Thickness(4,12,4,15);
            } else {
                if(!compact) {
                    var labels=Add(body,G(27,98,70,82,0));labels.Margin=new Thickness(5,0,5,0);
                    Add(labels,T("自选  "+codes.Count,11,Muted));
                    Add(labels,T("分时",11,Muted),1).HorizontalAlignment=H.Center;
                    Add(labels,T("最新价",11,Muted),2).HorizontalAlignment=H.Right;
                    Add(labels,T("涨跌幅",11,Muted),3).HorizontalAlignment=H.Right;
                }
                double rh=compact?33:51;
                int maxRows=Math.Max(2,Math.Min(compact?6:7,(int)((SystemParameters.WorkArea.Height-310)/rh)));
                bool more=codes.Count>maxRows;
                var list=new StackPanel();
                foreach(string code in codes) {
                    string id=code;
                    var q=Get(id);
                    var grid=G(rh-1,compact?0:more?83:98,compact?1:70,compact?85:82,compact?84:0);
                    grid.Margin=new Thickness(5,0,5,0);
                    string name=q==null?(loading?"读取中":"暂无报价"):q.Name;
                    if(compact)Add(grid,T(name,13,Text,true));
                    else {
                        Add(grid,Duo(name,id.Substring(2)));
                        Add(grid,Chart(id,64,26),1);
                    }
                    Add(grid,T(q==null?"—":q.Format(q.Price),compact?15:16,Tone(q),true,true),2).HorizontalAlignment=H.Right;
                    string tone=Tone(q);
                    var badge=Box(T(q==null?"—":q.Change,13,tone,true,true),tone==Up?"#40232D":tone==Down?"#14332F":"#253140",6);
                    badge.Width=69;badge.Height=26;badge.HorizontalAlignment=H.Right;((TextBlock)badge.Child).HorizontalAlignment=H.Center;
                    Add(grid,badge,3);
                    if(unavailable.Contains(id))grid.Opacity=.5;
                    Add(list,Act(grid,Info(q),()=>{detail=id;Draw();LoadLine(id);}));
                    if(id!=codes.Last())Rule(list);
                }
                if(more) {
                    var viewer=Add(body,new ScrollViewer{Content=list,Height=maxRows*rh,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
                    viewer.ScrollToVerticalOffset(scroll);
                    viewer.ScrollChanged+=(o,e)=>{scroll=viewer.VerticalOffset;foreach(var id in codes.Skip((int)(scroll/rh)).Take(maxRows+1))if(!compact)LoadLine(id);};
                } else Add(body,list);
            }
        }
        string QuoteStatus() {
            var now=Market.Now;
            var q=AllCodes().Select(Get).Where(x=>x!=null).OrderByDescending(x=>x.Stamp).FirstOrDefault();
            string msg="正在读取行情";

            if(failed)msg=q==null?"连接失败 · 自动重试中":"离线 · 上次 "+q.Stamp.ToString("MM-dd HH:mm:ss");
            else if(q!=null) {
                bool today=q.Stamp.Date==now.Date;
                bool open=today && ((now.Hour*100+now.Minute>=930 && now.Hour*100+now.Minute<1130)||(now.Hour>=13 && now.Hour<15));
                bool delayed=open&&(now-q.Stamp).TotalMinutes>2;

                msg=(unavailable.Count>0?"部分缺失":delayed?"行情延迟":q.Source+"行情")+"  "+q.Stamp.ToString("MM-dd  HH:mm:ss");
            }
            return msg;
        }
    }
}
