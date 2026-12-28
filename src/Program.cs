using System;
using System.IO;
using System.Windows.Forms;

namespace R6VegasKoreanPatcher
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling", false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths", false);
            try
            {
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                if (args.Length == 0) { Application.Run(new MainForm()); return 0; }
                // 아래는 개발용 확인 명령이다.
                string assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");
                int last = -1;
                Action<int> report = v => { if (v / 1000 != last) { last = v / 1000; Console.WriteLine("progress " + v / 100 + "%"); } };
                if (args[0] == "--render-preview" && args.Length >= 2)
                { using (var form = new MainForm()) { if (args.Length > 2) form.SelectXboxPreview(); form.RenderPreview(Path.GetFullPath(args[1])); } }
                else if (args[0] == "--steam" && args.Length <= 3 && args.Length >= 2) new SteamPatchEngine(report, Console.WriteLine).Run(Path.GetFullPath(args[1]), Path.Combine(assets, "Steam"), ParseCheats(args, 2), ParseBloom(args, 2, Bloom.Keep));
                else if (args[0] == "--restore" && args.Length == 2) new SteamPatchEngine(report, Console.WriteLine).Restore(Path.GetFullPath(args[1]));
                else if (args[0] == "--patch" && args.Length <= 4 && args.Length >= 3)
                {
                    var sources = XboxSource.Detect(args[1]);
                    Storage.Require(sources.Count == 1, "원본을 찾을 수 없습니다: " + args[1]);
                    string kinds = args[2].ToLowerInvariant();
                    var outputs = new XboxPatchEngine.Outputs { Iso = kinds.Contains("iso"), God = kinds.Contains("god"), Xex = kinds.Contains("xex") };
                    foreach (string r in new XboxPatchEngine(report, Console.WriteLine).Run(sources[0], Path.Combine(assets, "Xbox360"), outputs, ParseCheats(args, 3), ParseBloom(args, 3, Bloom.Original))) Console.WriteLine("result " + r);
                }
                else throw new ArgumentException("지원하지 않는 인수입니다.");
                return 0;
            }
            catch (Exception e)
            {
                Log(e);
                if (args.Length > 0) { Console.Error.WriteLine(e.GetType().Name + ": " + e.Message); return 1; }
                MessageBox.Show(e.Message, "R6VegasKoreanPatcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        // 치트 인수: difficulty, team, scenes, pad 를 이어 쓴다 (예: difficulty+team)
        private static Cheats ParseCheats(string[] args, int index)
        {
            string text = args.Length > index ? args[index].ToLowerInvariant() : "";
            return new Cheats { Difficulty = text.Contains("difficulty"), Teammates = text.Contains("team"), Scenes = text.Contains("scenes"), Gamepad = text.Contains("pad") };
        }

        // 블룸 인수: 치트 인수에 bloom50처럼 이어 쓴다 (예: team+bloom50)
        private static int ParseBloom(string[] args, int index, int missing)
        {
            var match = System.Text.RegularExpressions.Regex.Match(args.Length > index ? args[index].ToLowerInvariant() : "", @"bloom(\d{1,3})");
            return match.Success ? int.Parse(match.Groups[1].Value) : missing;
        }

        internal static void Log(Exception error)
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "R6VegasKoreanPatcher", "logs");
                Directory.CreateDirectory(path); File.AppendAllText(Path.Combine(path, DateTime.Now.ToString("yyyyMMdd") + ".log"), DateTime.Now.ToString("o") + " " + error + Environment.NewLine);
            }
            catch { }
        }
    }
}
