using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace StockWatch {
    partial class Widget {
        // Three interactions, three variants each, independent of the market commentary.
        static readonly string[][] gestures={
            new[]{
                "收到击掌！再来一个！","哇！谁按了我的加速键？","摸一下，电量立刻满格！",
                "起飞啦！目标是哪块屏幕？","芜湖！这比坐过山车还爽！","飞行中的橘子，注意避让！",
                "漂亮着陆！给我打十分！","这里视野好，开工开工！","爪爪落地，继续给你加油！"
            },new[]{
                "嗯，耳朵后面也挠一下。","轻一点，我正听茶叶舒展。","摸摸头，烦恼少一点。",
                "慢些呀，我还端着这杯茶。","换个地方晒太阳，也好。","风吹过胡须，正舒服呢。",
                "放得真稳，一滴茶都没洒。","就在这儿吧，光线刚好。","坐稳了，给你也倒一杯。"
            },new[]{
                "眼镜歪了，劳驾扶正。","点我不算刷新行情哦。","再戳一下，我就收罐头了。",
                "搬家？我的纸箱呢？","提猫可以，别拎领带。","请问这趟有里程积分吗？",
                "坐标已记下，搬家费另算。","着陆成功，眼镜还在。","嗯，新工位，旧键盘。"
            }
        };
        static readonly BitmapSource[,] poses=new BitmapSource[3,7];
        static int Pose(int line){
            if(line<12)return line/4;
            return new[]{6,5,6,0,2,6,5,6}[line-12];
        }
        static BitmapSource Expression(int id,int pose){
            if(poses[id,pose]!=null)return poses[id,pose];
            if(pose==6)return poses[id,6]=(BitmapSource)Portrait(id,68).Source;
            var sheet=new BitmapImage();
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("sheet"+id)){
                sheet.BeginInit();sheet.CacheOption=BitmapCacheOption.OnLoad;sheet.StreamSource=s;sheet.EndInit();
            }
            sheet.Freeze();
            for(int i=0;i<6;i++) {
                var r=SpriteRect(id,i,sheet.PixelWidth,sheet.PixelHeight);
                var face=new CroppedBitmap(sheet,r);face.Freeze();poses[id,i]=face;
            }
            return poses[id,pose];
        }
        static Int32Rect SpriteRect(int id,int i,int w,int h){
            return new Int32Rect(i%3*w/3,i/3*h/2,w/3,h/2);
        }
        static DoubleAnimationUsingKeyFrames Motion(int ms,params double[] v) {
            var anim=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            for(int i=0;i<v.Length;i++)
                anim.KeyFrames.Add(new SplineDoubleKeyFrame(v[i],KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms*i/(v.Length-1))),new KeySpline(.28,.12,.38,1)));
            return anim;
        }
        static void Animate(Image image,int id,int cue) {
            var rotation=new RotateTransform();
            var shift=new TranslateTransform();
            var tr=new TransformGroup();tr.Children.Add(rotation);tr.Children.Add(shift);
            image.RenderTransformOrigin=new Point(.5,cue==21?.1:.85);image.RenderTransform=tr;
            int time=id==0?540:id==1?1050:680;
            double side=cue%2==0?1:-1;
            double amp=cue==20?1.3:cue==22?1.15:.75+.1*(cue%4);
            if(cue==21){
                var swing=Motion(id==0?540:id==1?1350:810,0,10,-9,0);
                swing.RepeatBehavior=RepeatBehavior.Forever;
                rotation.BeginAnimation(RotateTransform.AngleProperty,swing);
                return;
            }
            double jump=(id==0?9:id==1?3:5)*amp;
            if(cue==22)shift.BeginAnimation(TranslateTransform.YProperty,Motion(time,-jump,3,-jump*.4,1,0));
            else if(cue>=4&&cue<8)shift.BeginAnimation(TranslateTransform.YProperty,Motion(time,0,5,3,5,0));
            else shift.BeginAnimation(TranslateTransform.YProperty,Motion(time,0,-jump,0,id==0?-jump*.55:0,0));
            double angle=side*(id==0?6:id==1?4:10)*amp;
            rotation.BeginAnimation(RotateTransform.AngleProperty,id==2?Motion(time,0,angle,angle,-2,0):Motion(time,0,-angle,angle,-angle*.35,0));
        }
        static void Spark(Grid stage,int id,int cue){
            string symbol=cue==21?"~":cue==22?"✦":cue==20?new[]{"!","♡","?"}[id]:
                new[]{"✦","♡","✧","!","…","♡","!","·","~","·","♪","…","✦","♡","!","✧","~","·","♪","♡"}[cue];
            for(int i=0;i<3;i++){
                var t=Add(stage,T(symbol,14+i*2,id==0?"#FFAE2E":id==1?Mint:theme==1?"#8543BA":"#D4A2FF",true));
                t.IsHitTestVisible=false;
                var shift=new TranslateTransform();t.RenderTransform=shift;t.HorizontalAlignment=HorizontalAlignment.Center;
                int a=i==1?1:-1;int ms=id==0?600:id==1?1100:800;
                shift.BeginAnimation(TranslateTransform.XProperty,Motion(ms,18*a,30*a,36*a));
                shift.BeginAnimation(TranslateTransform.YProperty,Motion(ms,10*i-24,5*i-30,5*i-43));
                t.Opacity=0;t.BeginAnimation(UIElement.OpacityProperty,Motion(ms,0,1,1,.75,0));
            }
        }
        int gesture=-1;
        readonly int[,] gestureCount=new int[3,3];
        string response;
        bool catHeld,moved;
        Point holdPoint,holdOrigin;
        readonly DispatcherTimer resetGesture=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
        void CancelReaction(){gesture=-1;resetGesture.Stop();}
        void EndGesture(object sender,EventArgs args){CancelReaction();Draw();}
        void PlayGesture(int kind){
            gesture=kind;
            response=gestures[cat][3*kind+gestureCount[cat,kind]++%3];
            resetGesture.Stop();resetGesture.Tick-=EndGesture;resetGesture.Tick+=EndGesture;
            if(kind!=1)resetGesture.Start();
        }
        void AttachCat(Grid stage,TextBlock line,TextBlock label,bool animate){
            var image=Add(stage,Portrait(cat,CatSize));
            RenderPose(stage,image,line,label,animate);
            stage.MouseLeftButtonDown+=(o,e)=>{
                e.Handled=true;holdPoint=PointToScreen(e.GetPosition(this));
                holdOrigin=new Point(Left,Top);moved=false;
                catHeld=stage.CaptureMouse();
            };
            stage.MouseMove+=(o,e)=>{
                if(!catHeld || !stage.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
                var delta=PointToScreen(e.GetPosition(this))-holdPoint;
                var d=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(delta);
                if(DragCat(d))RenderPose(stage,image,line,label,true);
            };
            stage.MouseLeftButtonUp+=(o,e)=>{
                if(!catHeld)return;
                e.Handled=true;catHeld=false;stage.ReleaseMouseCapture();
                FinishCat();
                RenderPose(stage,image,line,label,true);
            };
            stage.LostMouseCapture+=(o,e)=>{if(catHeld){catHeld=false;CancelReaction();Draw();}};
        }
        bool DragCat(Vector d){
            if(!moved && d.Length<5)return false;
            bool first=!moved;
            if(first){moved=true;anchored=false;PlayGesture(1);}
            Left=holdOrigin.X+d.X;Top=holdOrigin.Y+d.Y;Dock();
            return first;
        }
        void FinishCat(){PlayGesture(moved?2:0);}
        void RenderPose(Grid stage,Image image,TextBlock line,TextBlock label,bool animate){
            int cue=gesture<0?phrase:20+gesture;
            image.Source=Expression(cat,gesture<0?Pose(phrase):3+gesture);
            if(gesture>=0){
                line.Text=response;label.Text=new[]{"摸摸头","搬家中","已落地"}[gesture];label.Foreground=Ink(Soft);label.ToolTip=null;
            }
            if(animate){
                while(stage.Children.Count>1)stage.Children.RemoveAt(1);
                Animate(image,cat,cue);Spark(stage,cat,cue);
            }
        }
    }
}
