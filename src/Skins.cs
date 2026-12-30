using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

namespace StockWatch {
    partial class Widget {
        static int theme=2;
        static readonly string[] Styles={"透明玻璃","樱花粉","蓝黑科技"};
        static readonly string[][] palettes={
            new[]{Bg,Panel,Line,Text,Soft,Muted,Mint,Up,Down,Hover,"#40232D","#14332F","#253140","#344150","#8DF1E0","#445060","#F9BA59"},
            new[]{"#242424","#65494949","#45FFFFFF","#FFFFFF","#F4F4F4","#E4E4E4","#99F5E9","#FF9094","#69F5BF","#B7616161","#B8522434","#B01A493F","#80444444","#75F4F4F4","#C8FFF3","#90DFDFDF","#FFDE84"},
            new[]{"#FFF6F8","#D9FFFFFF","#F2CEDB","#49243E","#75435D","#86566D","#B52262","#C91E46","#00735C","#FFDEEC","#FFE0EA","#DAF6ED","#F5E4EF","#EBC6D6","#D94987","#D49DB7","#A45D19"},
            new[]{"#060F20","#122743","#214363","#F2F8FF","#B3CCEB","#96B0D1","#5DDCFF","#FF7787","#4EE6B3","#203E61","#442239","#103B40","#1B3553","#2D5076","#90EFFF","#395673","#FFD371"}
        };
        static string Tint(string s) {
            int i=Array.IndexOf(palettes[0],s);
            return i<0?s:palettes[theme+1][i];
        }
        static Color C(string code){return (Color)ColorConverter.ConvertFromString(code);}
        void SetSurface(){
            var outer=(Border)Content;
            outer.CornerRadius=new CornerRadius(theme==2?12:19);
            outer.BorderBrush=Ink(new[]{"#96F4F4F4","#F5B9D1","#285B86"}[theme]);
            var gradient=new LinearGradientBrush(C(new[]{"#B23C3C3C","#FFF6FA","#102C4C"}[theme]),C(new[]{"#BE1D1D1D","#FFE7F0","#060D1D"}[theme]),75);
            if(theme==2)gradient.GradientStops.Add(new GradientStop(C("#09182F"),0.42));
            outer.Background=gradient;
        }
        static Border Choice(UIElement content,Action choose,bool chosen){
            var b=Act(content,"",choose,chosen?Hover:Panel);
            b.CornerRadius=new CornerRadius(10);
            b.BorderBrush=Ink(chosen?Mint:Line);b.BorderThickness=new Thickness(chosen?1.6:1);
            b.Margin=new Thickness(3,2,3,2);
            return b;
        }
        void Customize() {
            editing=true;detail=null;findVersion++;
            body.Children.Clear();Header("看盘猫与外观");
            var cards=Add(body,G(122,0,0,0));
            for(int i=0;i<3;i++){
                int id=i;
                var stack=new StackPanel{VerticalAlignment=V.Center};
                var pic=Add(stack,Portrait(i,64));
                if(cat==i){pic.Source=Expression(cat,Pose(preview));Animate(pic,cat,preview);}
                Add(stack,T(Cats[i],13,cat==i?Mint:Text,true)).HorizontalAlignment=H.Center;
                Add(stack,T(Moods[i],11.5,Soft)).HorizontalAlignment=H.Center;
                Add(cards,Choice(stack,()=>{CancelReaction();cat=id;preview=0;showCat=true;nextLine=DateTime.MinValue;Save();Customize();},cat==id&&showCat),i);
            }
            var demo=Add(body,G(46,0,45,30));
            Add(demo,T(Words[cat][preview],12.5,Text,true)).Margin=new Thickness(5,0,0,0);
            Add(demo,T((preview+1)+" / 20",11,Soft),1).HorizontalAlignment=H.Center;
            Add(demo,Icon(Refresh,"换一句",()=>{preview=(preview+1)%20;Customize();},Mint),2);
            Rule(body);
            Add(body,T("界面主题",12,Soft,true)).Margin=new Thickness(4,10,0,5);
            var swatches=Add(body,G(69,0,0,0));
            for(int i=0;i<3;i++){
                int id=i;
                var sample=new StackPanel{VerticalAlignment=V.Center};
                var strip=Add(sample,new Border{CornerRadius=new CornerRadius(6),Height=24,Width=81,
                    Background=new LinearGradientBrush(C(new[]{"#A1CACACA","#FFD8E7","#174F85"}[i]),C(new[]{"#86474747","#FF83B7","#060C20"}[i]),30)});
                var wave=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,12 L10,6 18,9 25,2 32,8 43,4 49,8 62,0"),
                    Stroke=Ink(new[]{"#FFFFFF","#C82C6B","#56DCFF"}[i]),StrokeThickness=1.5,HorizontalAlignment=H.Center,VerticalAlignment=V.Center};
                strip.Child=wave;
                var t=Add(sample,T(Styles[i],12,theme==id?Mint:Text,true));t.HorizontalAlignment=H.Center;t.Margin=new Thickness(0,4,0,0);
                Add(swatches,Choice(sample,()=>{theme=id;SetSurface();Save();Customize();},theme==id),i);
            }
            var opts=Add(body,G(51,0,0,0));
            Action<int,string,bool,Action> opt=(n,title,on,change)=>{
                var toggle=Add(opts,Button(title+(on?"  ✓":"  −"),()=>{change();Save();Customize();},on),n);
                toggle.Margin=new Thickness(3,0,3,0);
            };
            opt(0,"看盘猫",showCat,()=>showCat=!showCat);
            opt(1,"精简模式",compact,()=>compact=!compact);
            opt(2,"大盘指数",showIndex&&!compact,()=>{showIndex=compact||!showIndex;compact=false;});
            Add(body,Button("完成",Home,true)).Margin=new Thickness(3,0,3,9);
        }
    }
}
