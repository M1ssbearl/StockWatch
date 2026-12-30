using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows;

namespace StockWatch {
    partial class Widget {
        [STAThread] static void Main(string[] args) {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit=8;
            bool displayTest=args.Contains("--check-display");
            bool test=args.Contains("--check")||displayTest;
            bool created;
            using(var instance=new Mutex(true,@"Local\StockWatch_Ashare_Widget_v1"+(test?"_test":""),out created))
            using(signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\StockWatch_Ashare_Show_v1")){
                if(!created){if(!test)signal.Set();return;}
                var app=new Application();
                var w=new Widget(test);
                if(!test && args.Length==2 && args[0]=="--detail" && w.codes.Contains(args[1])){w.detail=args[1];w.Draw();}
                if(displayTest) {
                    w.InitDisplayControls();w.Loaded+=(o,e)=>w.VerifyDisplay();
                } else if(test) {
                    w.ShowActivated=false;w.Opacity=0;w.Loaded+=(o,e)=>w.Verify();
                }
                app.Run(w);
            }
        }
    }
}
