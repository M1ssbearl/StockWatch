using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using IOPath = System.IO.Path;

namespace StockWatch {
    partial class Widget {
        void Snapshot(string file) {
            UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(ActualWidth),(int)Math.Ceiling(ActualHeight),96,96,PixelFormats.Pbgra32);
            bitmap.Render((Visual)Content);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var stm=File.Create(IOPath.Combine(Dir,file+".png")))encoder.Save(stm);
        }
        async void Verify() {
            try {
                var ids=AllCodes();
                var batch=await Task.Run(()=>Market.Fetch(ids,false));
                foreach(var q in batch)quotes[q.Code]=q;
                loading=false;
                var tasks=codes.Select(id=>Task.Run(()=>Market.Minutes(id))).ToArray();
                var results2=await Task.WhenAll(tasks);
                for(int i=0;i<codes.Count;i++)if(results2[i]!=null)lines[codes[i]]=results2[i];
                Draw();await Task.Delay(250);Snapshot("main");
                if(Words.Length!=3 || Words.Any(w=>w.Length!=20) || Words.SelectMany(w=>w).Distinct().Count()!=60)
                    throw new Exception("Expected 60 unique phrases");
                for(int i=0;i<3;i++){
                    theme=i;cat=(i+1)%3;SetSurface();nextLine=DateTime.MinValue;Draw();await Task.Delay(120);Snapshot("theme"+i);
                    Customize();await Task.Delay(100);Snapshot("options"+i);Home();
                }
                detail=codes.First();Draw();await Task.Delay(120);Snapshot("detail");
                compact=true;Home();await Task.Delay(120);Snapshot("compact");
                Manage();await Task.Delay(140);Snapshot("edit");
                var second=await Task.Run(()=>Market.Fetch(ids,true));
                var find=await Task.Run(()=>Market.Find("茅台"));
                var bj=await Task.Run(()=>Market.Find("920047"));
                search.Text="gzmt";
                for(int step=0;step<60 && results.Children.Count==0;step++)await Task.Delay(100);
                if(results.Children.Count==0) throw new Exception("Pinyin search failed");
                Snapshot("search");Home();
                var data=await Task.Run(()=>Market.Quotes(ids));
                var log=new List<string>{"Tencent "+batch.Count+" Sina "+second.Count+" charts "+lines.Count,
                    "Search "+find.First().Name+" Beijing "+bj.First().Name,"Stamp "+batch.First().Stamp+" -> "+data.First().Stamp};
                log.AddRange(data.Select(q=>q.Code+" "+q.Name+" "+q.Format(q.Price)+" "+q.Change+" "+q.Stamp));
                if(batch.Count!=ids.Length || second.Count!=ids.Length || lines.Count!=codes.Count || find[0].Code!="sh600519" || Market.Code("000001")!="sz000001")throw new Exception("Data verification failed: "+string.Join(" ",log));
                codes.Add(bj.First().Code);Move(bj.First().Code,0);
                Remove("sz000001");seconds=10;compact=true;Topmost=false;Save();
                codes.Clear();compact=false;seconds=5;LoadConfig();
                if(codes.Count!=4 || codes.First()!="bj920047" || codes.Contains("sz000001") || !compact || seconds!=10 || Topmost)
                    throw new Exception("Settings round trip failed");
                log.Add("Pinyin search, reorder, removal and settings round trip OK");
                if(!AddStock(batch.First(q=>q.Code=="sz000001"))||AddStock(bj.First()))throw new Exception("Add failed");
                cat=2;theme=1;showIndex=false;Save();
                cat=0;theme=2;showIndex=true;LoadConfig();SetSurface();
                if(codes.Count!=5 || cat!=2 || theme!=1 || showIndex)throw new Exception("Settings failed");
                Remove("sz000001");showIndex=true;
                log.Add("Single list, add, duplicate check and reload OK");
                if(gestures.SelectMany(w=>w).Distinct().Count()!=27)throw new Exception("Missing gesture lines");
                for(int i=0;i<3;i++){
                    cat=i;theme=(i+2)%3;SetSurface();compact=true;nextLine=DateTime.MinValue;Draw();await Task.Delay(100);
                    for(int k=0;k<7;k++)if(Expression(cat,k).PixelWidth<60)throw new Exception("Missing cat pose");
                    moved=false;FinishCat();Draw();await Task.Delay(100);Snapshot("tap"+i);
                    if(gesture!=0)throw new Exception("Tap test failed");
                    holdOrigin=new Point(Left,Top);
                    if(DragCat(new Vector(2,1)) || !DragCat(new Vector(-18,-18)) || gesture!=1 || Left>=holdOrigin.X)
                        throw new Exception("Drag test failed");
                    Draw();await Task.Delay(100);Snapshot("drag"+i);
                    catHeld=true;var before=body.Children[0];Draw();catHeld=false;
                    if(body.Children[0]!=before)throw new Exception("Quote refresh replaced held cat");
                    FinishCat();Draw();await Task.Delay(100);Snapshot("drop"+i);
                    if(gesture!=2)throw new Exception("Drop test failed");
                    CancelReaction();anchored=true;Dock();
                }
                log.Add("Three tap, move, refresh and release sequences passed, 21 poses and 27 gesture lines loaded");
                compact=false;failed=true;unavailable.UnionWith(codes);Draw();await Task.Delay(100);Snapshot("offline");
                File.WriteAllLines(IOPath.Combine(Dir,"check.log"),log);
            } catch(Exception ex){File.WriteAllText(IOPath.Combine(Dir,"check.log"),ex.ToString());Environment.ExitCode=1;}
            Close();
        }

        // Hit-test a point inside this layered window. Never send clicks to another application.
        async void VerifyDisplay() {
            string file=System.IO.Path.Combine(Dir,"display-check.log");
            try {
                Topmost=true;
                await Task.Delay(350);
                var pt=PointToScreen(new Point(75,27));
                var p=new System.Drawing.Point((int)pt.X,(int)pt.Y);
                using(var menu=BuildSettings()) {
                    Forms.TrackBar slider=null;
                    foreach(Forms.ToolStripItem item in menu.Items) {
                        var host=item as Forms.ToolStripControlHost;
                        if(host!=null)slider=host.Control as Forms.TrackBar;
                    }
                    if(slider==null || (GetStyle(hwnd,ExStyle)&LayeredStyle)==0)throw new Exception("Layered window or slider missing");
                    slider.Value=42;
                    menu.Show(new System.Drawing.Point(p.X-20,p.Y),Forms.ToolStripDropDownDirection.AboveLeft);
                    await Task.Delay(200);
                    using(var preview=new System.Drawing.Bitmap(menu.Width,menu.Height)) {
                        menu.DrawToBitmap(preview,menu.ClientRectangle);
                        preview.Save(System.IO.Path.Combine(Dir,"display-menu.png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                    await Task.Delay(400);
                    if(Math.Abs(Opacity-0.58)>0.001 || WindowFromPoint(p)!=hwnd) throw new Exception("Slider or normal hit test failed");
                    passItem.PerformClick();
                    menu.Close();
                    await Task.Delay(160);
                    if(!clickThrough || WindowFromPoint(p)==hwnd)throw new Exception("Click-through failed");
                    transparency=0;clickThrough=false;LoadConfig();
                    if(transparency!=42 || !clickThrough)throw new Exception("Persistence failed");
                }
                using(var secondMenu=BuildSettings()) {
                    Forms.TrackBar slider=null;
                    foreach(Forms.ToolStripItem item in secondMenu.Items) {
                        var host=item as Forms.ToolStripControlHost;
                        if(host!=null)slider=host.Control as Forms.TrackBar;
                    }
                    secondMenu.Show(new System.Drawing.Point(p.X-20,p.Y),Forms.ToolStripDropDownDirection.AboveLeft);
                    slider.Value=90;
                    await Task.Delay(140);
                    if(WindowFromPoint(p)==hwnd)throw new Exception("Click-through lost after slider change");
                    passItem.PerformClick();
                    secondMenu.Close();
                    await Task.Delay(160);
                    if(clickThrough || WindowFromPoint(p)!=hwnd)throw new Exception("Normal input was not restored");
                }
                using(var lastMenu=BuildSettings()) {
                    foreach(Forms.ToolStripItem item in lastMenu.Items) {
                        var host=item as Forms.ToolStripControlHost;
                        if(host!=null)((Forms.TrackBar)host.Control).Value=0;
                    }
                    if(Opacity!=1)throw new Exception("Opacity reset failed");
                    await Task.Delay(400);
                    File.WriteAllText(file,"PASS: slider, hit test before/during/after click-through, persistence, opacity reset. Hotkey registered="+hotkey);
                }
            }catch(Exception ex){Environment.ExitCode=1; File.WriteAllText(file,ex.ToString());}
            Close();
        }
    }
}
