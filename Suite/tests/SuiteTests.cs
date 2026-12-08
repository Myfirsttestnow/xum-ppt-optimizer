using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using XumPptOptimizer;

public static class SuiteTests
{
    static int assertions;
    public static void Check(bool condition,string description){if(!condition)throw new Exception(description);assertions++;}
    static void Pump(Task task)
    {var watch=Stopwatch.StartNew();while(!task.IsCompleted && watch.ElapsedMilliseconds<45000){Application.DoEvents();Thread.Sleep(5);}if(!task.IsCompleted)throw new TimeoutException("Workspace load stalled");task.GetAwaiter().GetResult();Application.DoEvents();}
    static void VerifySources(SuiteForm form,string path)
    {Check(form.Workspace!=null,"Workspace populated");Check(form.Workspace.Source==Path.GetFullPath(path),"Shared source matches chosen deck");Check(form.MediaPanel.LoadedAnalysis.Source==form.FontsPanel.LoadedReport.Presentation,"Both modules refer to the same file");Check(form.Workspace.Media.SlideCount==form.Workspace.Fonts.SlideCount,"Slide order/count agree");}
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            string folder=args[0],first=Path.Combine(folder,"Primeiro.pptx"),second=Path.Combine(folder,"Segundo.pptx");
            using(var form=new SuiteForm(null,false,new UpdateService(new NoNetwork(),Path.Combine(folder,"settings")),false))
            {
                // Expose child visibility for an in-memory render without showing
                // or moving a desktop window.
                typeof(Control).GetMethod("SetState",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,new object[]{2,true});
                var handle=form.Handle;form.ClientSize=new Size(1480,910);form.PerformLayout();
                Check(form.Icon!=null,"Custom app icon embedded");Check(!form.MediaPanel.TopLevel && !form.FontsPanel.TopLevel,"Both engines are hosted within one application window");
                Check(new Uri(Product.WhatsApp).Host=="wa.me" && new Uri(Product.WhatsApp).AbsolutePath=="/5511987614884","WhatsApp targets the user's exact contact");
                Check(Product.Publisher=="XumWorks" && Product.Name=="Xum PPT Optimizer","Branding constants");
                Check(!form.FontsPanel.SearchOnLoad,"Local combined analysis does not require network access");
                Pump(form.LoadPresentationAsync(first));VerifySources(form,first);
                Check(form.Workspace.Media.Videos.Count==1,"Video list retained in combined analysis");Check(form.Workspace.Fonts.Fonts.Any(f=>f.Name=="Arial" && f.UsedInText),"Used font identified in combined analysis");
                for(int i=0;i<4;i++){form.SelectPage(i);Application.DoEvents();}
                // Existing per-module load actions must route through the shared loader.
                var load=typeof(PptVideoSeparador.MainForm).GetMethod("Analyze",BindingFlags.NonPublic|BindingFlags.Instance);
                Pump((Task)load.Invoke(form.MediaPanel,new object[]{second}));VerifySources(form,second);
                Check(form.Workspace.Media.Videos.Count==0,"Prior video's rows do not leak into second deck");
                var fontLoad=typeof(PptFontes.MainForm).GetMethod("Analyze",BindingFlags.NonPublic|BindingFlags.Instance);
                Pump((Task)fontLoad.Invoke(form.FontsPanel,new object[]{first}));VerifySources(form,first);
                var fontBusy=typeof(PptFontes.MainForm).GetMethod("SetBusy",BindingFlags.NonPublic|BindingFlags.Instance);
                fontBusy.Invoke(form.FontsPanel,new object[]{true});Check(form.IsWorking,"Shared workspace sees font work");Pump(form.LoadPresentationAsync(second));VerifySources(form,first);fontBusy.Invoke(form.FontsPanel,new object[]{false});
                var canceled=form.LoadPresentationAsync(second);form.RequestCancellation();Pump(canceled);
                Check(!form.IsWorking,"Canceled load unlocks application");Check(form.Workspace==null && form.MediaPanel.LoadedAnalysis==null && form.FontsPanel.LoadedReport==null,"Cancellation does not leave two different loaded decks");
                Pump(form.LoadPresentationAsync(Path.Combine(folder,"missing.pptx")));
                Check(form.LastError!=null && form.Workspace==null,"Bad input reports a failure instead of hanging");Check(form.MediaPanel.LoadedAnalysis==null && form.FontsPanel.LoadedReport==null,"Both panels clear after failed load");
                Pump(form.LoadPresentationAsync(first));VerifySources(form,first);
                form.SelectPage(0);form.PerformLayout();Application.DoEvents();
                using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(folder,"interface-overview.png"));}
                form.SelectPage(1);form.PerformLayout();Application.DoEvents();
                using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(folder,"interface-media.png"));}
                form.SelectPage(2);form.PerformLayout();Application.DoEvents();
                using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(folder,"interface-fonts.png"));}
            }
            UpdateTests.Run(folder,args[1],args[2]);
            Console.WriteLine("PASS: "+assertions+" integration and update assertions");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
    sealed class NoNetwork : IUpdateTransport
    {
        public string GetText(string url,int max,CancellationToken token){throw new Exception("Unexpected network access during local analysis");}
        public void Download(string url,string path,long bytes,CancellationToken token,Action<long,long> progress){throw new Exception("Unexpected download");}
    }
}
