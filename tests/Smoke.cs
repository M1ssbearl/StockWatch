using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StockWatch {
    // Compiled only into Smoke.exe. Run on an STA thread without displaying a window.
    static class Smoke {
        [STAThread]
        static int Main() {
            try {
                new Application();
                var window = new Widget(true);
                window.TestOffline();
                window.Close();
                Console.WriteLine("PASS: offline data, cat art, themes, settings and watchlist");
                return 0;
            } catch (Exception error) {
                Console.Error.WriteLine(error);
                return 1;
            }
        }
    }

    partial class Widget {
        static void Expect(bool value, string message) {
            if (!value) throw new InvalidOperationException(message);
        }

        // Render the WPF content directly. This never captures the user's screen.
        void RenderSample(string name) {
            var content = (FrameworkElement)Content;
            content.UpdateLayout();
            content.Measure(new Size(362, double.PositiveInfinity));
            var size = new Size(362, Math.Ceiling(content.DesiredSize.Height));
            content.Arrange(new Rect(size));
            content.UpdateLayout();
            Expect(size.Height >= 100 && size.Height < 800, "Unexpected layout size");
            if (name == "appearance") Expect(size.Height >= 400, "Cropped preferences");
            if (name == "compact") Expect(size.Height < 270, "Compact view height");
            var image = new RenderTargetBitmap(724, (int)size.Height * 2, 192, 192, PixelFormats.Pbgra32);
            image.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var file = File.Create(System.IO.Path.Combine(Dir, name + ".png"))) encoder.Save(file);
        }

        internal void TestOffline() {
            Expect(Market.Code(" 600000 ") == "sh600000", "Shanghai prefix");
            Expect(Market.Code("000001") == "sz000001", "Shenzhen prefix");
            Expect(Market.Code("920047") == "bj920047", "Beijing prefix");
            Expect(Market.Code("SH000001") == "sh000001", "Explicit prefix");
            Expect(Market.Code("12345") == "" && !Market.IsCode("sz000001x"), "Invalid code");
            Expect(new Quote { Code="sh510000" }.Format(1.125) == "1.125", "ETF precision");
            Expect(new Quote { Code="sz000001" }.Change == "—", "Missing quote");
            Expect(Words.Length == 3 && Words.All(a => a.Length == 20) &&
                Words.SelectMany(a => a).Distinct().Count() == 60, "Cat phrases");
            Expect(gestures.SelectMany(a => a).Distinct().Count() == 27, "Gesture phrases");
            for (int i = 0; i < 3; i++)
                for (int p = 0; p < 7; p++)
                    Expect(Expression(i, p).PixelWidth >= 60, "Missing sprite");

            codes.Clear();
            loading = false;
            showIndex = false;
            var labels = new[] { "喵星动力", "月光鱼铺", "云朵邮局", "星绒工坊" };
            var prices = new[] { 52.29, 34.58, 19.90, 74.25 };
            var previous = new[] { 50.00, 35.00, 20.00, 75.00 };
            for (int i = 0; i < labels.Length; i++) {
                var q = new Quote { Code="sz7700" + (21 + i), Name=labels[i],
                    Stamp=new DateTime(2025, 1, 2, 14, 30, 0), Previous=previous[i],
                    Price=prices[i], Percent=(prices[i] / previous[i] - 1) * 100 };
                Expect(AddStock(q) && !AddStock(q), "Add and reject duplicate");
                var series = new Series { Day="20250102" };
                for (int j = 0; j < 52; j++) {
                    var x = j / 51.0;
                    series.Values.Add(q.Previous + (q.Price - q.Previous) *
                        (x + .12 * Math.Sin(j * .4 + i) + .055 * Math.Cos(j * 1.73)));
                }
                lines[q.Code] = series;
            }
            for (int i = 0; i < 3; i++) {
                cat = i;
                theme = new[] { 2, 0, 1 }[i];
                turn = i - 1;
                lastMood = -1;
                nextLine = DateTime.MinValue;
                SetSurface();
                Draw();
                RenderSample(new[] { "orange", "white", "black" }[i]);
            }
            Customize();
            RenderSample("appearance");
            compact = true;
            Home();
            RenderSample("compact");

            string first = codes[0];
            string last = codes.Last();
            Move(last, 0);
            Remove(first);
            transparency = 42;
            clickThrough = true;
            seconds = 10;
            Save();
            codes.Clear();
            transparency = 0;
            clickThrough = compact = false;
            cat = theme = 0;
            LoadConfig();
            Expect(codes.Count == 3 && codes[0] == last && !codes.Contains(first), "Watchlist persistence");
            Expect(transparency == 42 && clickThrough && compact && seconds == 10 &&
                cat == 2 && theme == 1 && !showIndex, "Preference persistence");
            File.Delete(Config);
        }
    }
}
