using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

namespace StockWatch {
    partial class Widget {
        void Detail() {
            string id=detail;
            var q=Get(id);
            Header(q==null?id.ToUpperInvariant():q.Name+"  "+id.ToUpperInvariant());
            var top=Add(body,G(46,0,100));
            Add(top,T(q==null?"—":q.Format(q.Price),27,Tone(q),true,true));
            Add(top,T(q==null?"—":q.Change,18,Tone(q),true,true),1).HorizontalAlignment=H.Right;
            string time=q==null?"暂无报价":q.Stamp.ToString("MM-dd  HH:mm:ss")+"  ·  "+q.Source;
            Add(body,T(unavailable.Contains(id)?"本次未更新   "+time:time,11.5,Soft));
            var chart=Box(Chart(id,314,95),Panel,9);
            chart.Padding=new Thickness(8,10,8,10);chart.Margin=new Thickness(0,10,0,6);
            Add(body,chart);
            var d=Add(body,G(27,0,0));
            Add(d,T("当日分时",11,Muted));
            Add(d,T(q==null?"":q.Stamp.ToString("yyyy-MM-dd"),11,Muted),1).HorizontalAlignment=H.Right;
            if(q!=null) {
                var stats=Add(body,G(52,0,0,0,0));
                int i=0;
                foreach(var n in new[]{q.Open,q.Previous,q.High,q.Low}) {
                    var a=Add(stats,new StackPanel(),i);
                    Add(a,T(new[]{"今开","昨收","最高","最低"}[i],11.5,Soft));
                    Add(a,T(q.Format(n),15,Text,true,true)).Margin=new Thickness(0,2,0,0);i++;
                }
            }
            var ops=Add(body,G(43,0,10,0));
            Add(ops,Button("移到首位",()=>{Move(id,0);Home();}));
            Add(ops,Button("移出自选",()=>{Remove(id);Home();}),2);
        }
        void Move(string id,int pos) {
            codes.Remove(id);codes.Insert(pos,id);scroll=0;Save();
        }
        void Remove(string id) {
            codes.Remove(id);lines.Remove(id);lastMinute.Remove(id);scroll=0;Save();
        }
        bool AddStock(Quote item){
            if(codes.Count>=50||codes.Contains(item.Code))return false;
            codes.Add(item.Code);
            if(item.Price>0)quotes[item.Code]=item;
            Save();return true;
        }
        TextBox search;
        StackPanel results;
        TextBlock hint;
        void Manage() {
            editing=true;detail=null;findVersion++;
            body.Children.Clear();Header("添加股票");
            var input=Add(body,G(40,0,9,60));
            search=new TextBox{Background=Ink(Panel),Foreground=Ink(Text),CaretBrush=Ink(Mint),BorderThickness=new Thickness(1),
                BorderBrush=Ink(Line),FontSize=14,Height=31,Padding=new Thickness(8,0,8,0),VerticalContentAlignment=V.Center,MaxLength=30};
            Add(input,search);Add(input,Button("搜索",()=>Search(false),true),2);
            hint=Add(body,T("",11.5,Soft)); hint.Margin=new Thickness(2,6,0,8);
            Rule(body);results=new StackPanel();
            Add(body,new ScrollViewer{Content=results,Height=Math.Min(265,SystemParameters.WorkArea.Height-195),
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
            Add(body,Button("完成",Home,true)).Margin=new Thickness(0,6,0,10);
            search.TextChanged+=(o,e)=>Search(true);
            search.KeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Search(false);};
            CurrentList(); search.Focus();
        }
        void CurrentList() {
            results.Children.Clear();hint.Text="输入名称、拼音或 6 位代码    ·    已选 "+codes.Count+" / 50";
            int pos=0;
            foreach(string key in codes) {
                string id=key;var q=Get(id);int i=pos++;
                var g=Add(results,G(50,0,38,38));
                Add(g,Duo(q==null?id:q.Name,id));
                if(i>0) Add(g,Icon(Arrow,"向上移一位",()=>{Move(id,i-1);CurrentList();}),1);
                Add(g,Icon(Cross,"移出自选",()=>{Remove(id);CurrentList();},Up),2);
                Rule(results);
            }
        }
        async void Search(bool delay) {
            int v=++findVersion;
            string input=search.Text.Trim().ToLowerInvariant();
            if(input.Length==0){CurrentList();return;}
            results.Children.Clear();
            hint.Text="正在搜索…";
            if(delay)await Task.Delay(400);
            if(v!=findVersion)return;
            List<Quote> matches;
            try{ matches=await Task.Run(()=>Market.Find(input)); }
            catch(Exception){if(v==findVersion)hint.Text="搜索连接失败，请稍后重试";return;}
            if(v!=findVersion)return;
            matches=matches.GroupBy(x=>x.Code).Select(g=>g.First()).Take(25).ToList();
            var missing=matches.Where(x=>x.Stamp==DateTime.MinValue).Select(x=>x.Code).ToArray();
            if(missing.Length>0){
                try{
                    var fresh=await Task.Run(()=>Market.Quotes(missing));
                    if(v!=findVersion)return;
                    matches=matches.Select(x=>fresh.FirstOrDefault(t=>t.Code==x.Code)??x).ToList();
                }catch(Exception){if(v!=findVersion)return;}
            }
            hint.Text=matches.Count==0?"暂无结果，请检查名称、代码或网络":"点击「添加」加入自选，清空输入框可管理列表";
            foreach(var match in matches) {
                Quote item=match;
                var row=Add(results,G(55,0,82,63));row.Margin=new Thickness(2,0,4,0);
                Add(row,Duo(item.Name,item.Code));
                var price=Add(row,new StackPanel{VerticalAlignment=V.Center,HorizontalAlignment=H.Right,Margin=new Thickness(0,0,10,0)},1);
                Add(price,T(item.Format(item.Price),14,Tone(item),true,true)).HorizontalAlignment=H.Right;
                Add(price,T(item.Change,11.5,Tone(item),false,true)).HorizontalAlignment=H.Right;
                if(item.Price>0)price.ToolTip=Info(item);
                if(codes.Contains(item.Code))Add(row,T("已添加",12,Muted),2).HorizontalAlignment=H.Center;
                else Add(row,Button("添加",()=>{
                    if(!AddStock(item)){hint.Text="自选已满或已存在该股票";return;}
                    search.Clear();hint.Text="已添加 "+item.Name+"   ·   继续搜索或点击完成";UpdateQuotes();
                },true),2);
                Rule(results);
            }
        }
    }
}
