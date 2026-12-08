using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace XumPptOptimizer
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if(args.Length>0 && args[0]=="--apply-update")
            {int pid;if(args.Length!=5 || !int.TryParse(args[3],out pid))return 1;return UpdateService.ApplyFromHelper(args[1],args[2],pid,args[4]=="1");}
            if(args.Length>0 && args[0]=="--inspect")
            {
                try{if(args.Length<3)return 1;var result=UnifiedScanner.Scan(args[1],1920,1080,CancellationToken.None,null,!args.Contains("--skip-probe"));PptVideoSeparador.Engine.SaveJsonNew(args[2],new {Product=Product.Name,Version=Product.Version,Presentation=result.Source,Media=result.Media,Fonts=result.Fonts});return 0;}
                catch(Exception ex){if(args.Length>=3 && !System.IO.File.Exists(args[2]))PptVideoSeparador.Engine.SaveJsonNew(args[2],new {Error=ex.Message});return 1;}
            }
            if(args.Length>0 && new[]{"--scan","--resolve","--download"}.Contains(args[0]))return PptFontes.Program.Main(args);
            if(args.Length>0 && args[0].StartsWith("--",StringComparison.Ordinal))return PptVideoSeparador.Program.CommandLine(args);
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SuiteForm(args.Length>0?args[0]:null));return 0;
        }
    }
}
