using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace PptFontes
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length > 0 && args[0].StartsWith("--")) return Cli(args);
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(args.Length > 0 ? args[0] : null)); return 0;
        }
        public static string CacheFolder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PPTFontes", "catalogos"); } }
        static int Cli(string[] args)
        {
            try
            {
                if (args.Length < 3 || !new[] { "--scan", "--resolve", "--download" }.Contains(args[0])) throw new ArgumentException("Uso: PPT_Fontes.exe --scan arquivo.pptx relatorio.json | --resolve arquivo.pptx relatorio.json | --download arquivo.pptx pasta-destino");
                var report = Scanner.Scan(args[1], CancellationToken.None);
                if (args[0] == "--scan") { Reports.SaveJson(args[2], report); return 0; }
                var http = new FontHttp(); var catalog = new Catalog(http, CacheFolder);
                catalog.Load(CancellationToken.None, delegate { }, args.Contains("--refresh"));
                catalog.Resolve(report, CancellationToken.None);
                if (args[0] == "--resolve") { Reports.SaveJson(args[2], report); return catalog.Complete ? 0 : 2; }
                string folder = Downloads.NewFolder(args[2], args[1]);
                new Downloads(http, catalog).Download(report, report.Fonts.Where(x => x.Found && x.UsedInText), folder, CancellationToken.None, delegate { });
                return report.Fonts.Any(x => x.UsedInText && (!x.Found || x.Status != "Baixada")) ? 2 : 0;
            }
            catch (Exception ex)
            {
                if (args.Length >= 3 && args[0] != "--download")
                    try { Reports.SaveJson(args[2], new { Error = ex.Message }); } catch { }
                return 1;
            }
        }
    }
}
