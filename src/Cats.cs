using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

namespace StockWatch {
    partial class Widget {
        static readonly string[] Cats={"橘闪闪","白露","墨团"};
        static readonly string[] Moods={"热血派","淡定派","吐槽派"};
        // 0–3 positive, 4–7 negative, 8–11 near flat, 12–19 anytime.
        static readonly string[][] Words={
            new[]{
                "红了红了！我的尾巴要起飞啦！","这抹红，比我的头带还抢眼！","涨幅前面的小加号，闪闪发光！","快看！爪爪已经在鼓掌了！",
                "哎呀，绿了！先抱紧我的尾巴！","跌了也别慌，我给你打气！","这点绿，可吓不掉我的胡须！","爪子离开鼠标！先深呼吸！",
                "离昨收好近，咱俩比谁先动！","这点涨跌，我的尾巴都嫌小！","好安静呀，给你敲个小鼓！","贴着昨收走，像踩平衡木！",
                "头带系紧，橘闪闪就位！","你管计划，我管加油！","盯盘搭子上线！击个爪！","小鱼干备齐了，开工！",
                "我数三下，一起伸个懒腰！","嗓子喊哑了，喝水去！","分时线弯弯，像我的尾巴！","今天也要守住自己的节奏！"
            },new[]{
                "涨了些，茶还是慢慢喝。","一抹红落进杯里，像晚霞。","涨幅记下来，心情放平些。","红盘配清茶，刚刚好。",
                "绿了。先把肩膀放松吧。","跌幅我看见了，你慢慢说。","杯里是绿茶，屏上也有点绿。","低于昨收了，先看看原计划。",
                "离昨收不远，正好续一杯。","小小的波纹，像茶汤晃了一下。","涨跌很轻，呼吸也放轻。","靠着昨收，打个小盹吧。",
                "茶温正好，来坐一会儿。","我在这儿，陪你慢慢看。","看远处十秒，让眼睛歇歇。","不急着猜下一根线。",
                "听见了吗？我在打呼噜。","先把想法写下，再看数字。","窗外的云也走得很慢。","今天的耐心，给你分一半。"
            },new[]{
                "涨了。先别给猫窝加楼层。","看见加号了，我没戴反眼镜。","红的是报价，别急着开罐头。","这点红，够我多看两眼。",
                "跌了，别拿鼠标撒气。","这抹绿，眼镜布擦不掉。","负号是真的，别怪显示器。","绿了。我的罐头预算先保密。",
                "离昨收这么近，省路费呢？","这点涨跌，得拿放大镜看。","昨收旁边，是有猫薄荷吗？","小数点后面倒是挺热闹。",
                "我扶一下眼镜，你核一下代码。","我只管看盘，背锅另收费。","刷新再快，也看不到明天。","你在看线，我在看你。",
                "想听预测？我猜今晚吃鱼。","计划写哪儿了？别说在梦里。","别戳了，眼镜都要掉了。","鼠标归你，纸箱归我。"
            }
        };
        static readonly BitmapImage[] portraits=new BitmapImage[3];
        static Image Portrait(int i,int size){
            if(portraits[i]==null){
                var b=new BitmapImage();
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(new[]{"orange","white","black"}[i])){
                    b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=224;b.StreamSource=stream;b.EndInit();
                }
                b.Freeze();portraits[i]=b;
            }
            var image=new Image{Width=size,Height=size,Source=portraits[i],Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            return image;
        }
        int cat,phrase=12,turn=-1,preview=0;
        string focusId;
        int lastMood=-1;
        DateTime nextLine;
        bool showCat=true,showIndex=true;
        readonly int[,] counters=new int[3,4];
        void NextLine(){ CancelReaction();nextLine=DateTime.MinValue;Draw(); }
        const int CatSize=78;
        void Companion(){
            bool advance=DateTime.UtcNow>=nextLine || (focusId==null?codes.Count>0:!codes.Contains(focusId));
            if(advance){
                turn++; focusId=codes.Count>0?codes[turn%codes.Count]:null;
                nextLine=DateTime.UtcNow.AddSeconds(30);
            }
            Quote q=focusId==null?null:Get(focusId);
            bool valid=q!=null && !failed && !unavailable.Contains(focusId) && q.Price>0 && q.Previous>0;
            int mood=!valid || turn%3==2?3:q.Percent>0.1?0:q.Percent< -0.1?1:2;
            bool newLine=advance || lastMood!=mood;
            if(newLine){
                phrase=mood*4+(counters[cat,mood]++%(mood==3?8:4));lastMood=mood;
            }
            string label=valid && mood!=3?q.Name+"  "+q.Change:Moods[cat];
            var row=Add(body,G(CatSize,CatSize,8,0));
            row.Margin=new Thickness(0,1,0,5);
            var face=Add(row,new Grid{Background=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand,ToolTip="点击互动 · 拖动小猫移动窗口"});
            var right=Add(row,new Grid(),2);
            right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(28)});
            right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(2)});
            right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
            Add(right,Toolbar());
            var speech=new StackPanel{VerticalAlignment=V.Center,Margin=new Thickness(9,0,8,0)};
            var ticker=Add(speech,T(label,11.5,mood==3?Soft:Tone(q)));
            ticker.ToolTip=label;
            var line=Add(speech,T(Words[cat][phrase],13,Text,true));
            line.Margin=new Thickness(0,2,0,0);
            var b=Add(right,Act(speech,"点击换一句",NextLine,Panel));
            Grid.SetRow(b,2);
            b.CornerRadius=new CornerRadius(4,11,11,11);
            b.BorderThickness=new Thickness(1);b.BorderBrush=Ink(Line);
            AttachCat(face,line,ticker,newLine);
        }
    }
}
