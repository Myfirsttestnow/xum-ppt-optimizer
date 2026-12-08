using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using PptVideoSeparador;

public sealed class NativeCompositeSmoke : Form
{
    private readonly Label label=new Label { Dock=DockStyle.Fill,AutoSize=false };
    private readonly string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
    private string folder;
    [STAThread] public static int Main(string[] args)
    {
        if(args.Contains("--console"))
        {
            using(var smoke=new NativeCompositeSmoke())try{smoke.Run();File.WriteAllText(Path.Combine(smoke.folder,"PASS.txt"),"PASS");Console.WriteLine("PASS: "+smoke.folder);return 0;}
            catch(Exception ex){File.WriteAllText(Path.Combine(smoke.folder,"ERROR.txt"),ex.ToString());Console.Error.WriteLine(ex);return 1;}
        }
        Application.EnableVisualStyles();Application.Run(new NativeCompositeSmoke());return 0;
    }
    public NativeCompositeSmoke()
    {
        Text="Teste de fundo combinado";Width=600;Height=190;Controls.Add(label);
        folder=Path.Combine(root,"packaging","native-composite-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(folder);
        Shown+=async delegate
        {
            try{await Task.Run((Action)Run);Status("PASS: dois videos passaram a um MP4; texto preservado.");File.WriteAllText(Path.Combine(folder,"PASS.txt"),"PASS");}
            catch(Exception ex){Status("FALHA: "+ex.Message);File.WriteAllText(Path.Combine(folder,"ERROR.txt"),ex.ToString());}
        };
    }
    private void Status(string text){File.AppendAllText(Path.Combine(folder,"progress.txt"),text+Environment.NewLine);if(IsHandleCreated)BeginInvoke((Action)delegate{label.Text=text;});}
    private static void Release(object o){if(o!=null && Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
    private static string Hash(string file){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file)));}
    private static void Sta(Action action)
    {
        Exception error=null;var t=new System.Threading.Thread(delegate(){try{action();}catch(Exception e){error=e;}});
        t.SetApartmentState(System.Threading.ApartmentState.STA);t.Start();t.Join();if(error!=null)throw error;
    }
    private void Run()
    {
        string path=Path.Combine(folder,"Fixture.pptx"),input=Path.Combine(folder,"source_sample.mp4");
        VideoConverter.Run(Path.Combine(root,"tools","ffmpeg","ffmpeg.exe"),new[]{"-hide_banner","-nostdin","-loglevel","error","-n","-f","lavfi","-i","testsrc2=size=320x180:rate=25","-t","1.2","-c:v","libx264","-an",input},System.Threading.CancellationToken.None,null);
        Status("Criando uma apresentacao de teste, sem alterar as abertas.");
        Sta(delegate
        {
            object app=null,pres=null;
            try
            {
                try{app=Marshal.GetActiveObject("PowerPoint.Application");}catch(COMException){app=Activator.CreateInstance(Type.GetTypeFromProgID("PowerPoint.Application"));}
                dynamic ppt=app;pres=ppt.Presentations.Add(0);dynamic p=pres;p.PageSetup.SlideWidth=640f;p.PageSetup.SlideHeight=360f;
                dynamic slide=p.Slides.Add(1,12);
                for(int n=0;n<2;n++)
                {
                    dynamic movie=slide.Shapes.AddMediaObject2(input,0,-1,n*320f,80f,320f,180f);
                    movie.AnimationSettings.PlaySettings.PlayOnEntry=-1;movie.AnimationSettings.PlaySettings.LoopUntilStopped=-1;
                    movie.MediaFormat.StartPoint=200;movie.MediaFormat.EndPoint=900;Release(movie);
                    if(n==0){dynamic rectangle=slide.Shapes.AddShape(1,0f,300f,640f,60f);rectangle.Fill.ForeColor.RGB=255;Release(rectangle);}
                }
                dynamic text=slide.Shapes.AddTextbox(1,20f,15f,550f,45f);text.Name="Foreground editable";text.TextFrame.TextRange.Text="KEEP THIS TEXT EDITABLE";text.TextFrame.TextRange.Font.Size=28f;Release(text);
                p.SaveAs(path,24,0);Release(slide);p.Close();Release(pres);pres=null;
            }
            finally{if(pres!=null)try{dynamic p=pres;p.Saved=-1;p.Close();}catch(Exception){}Release(pres);Release(app);}
        });
        var a=Engine.Analyze(path);if(a.Videos.Count!=2)throw new Exception("Fixture media count");
        QualityAdvisor.Inspect(a);string hash=Hash(path);var plan=CompositePlan.Create(a,a.Videos);
        if(plan.BakedIds.Count!=3 || plan.ForegroundIds.Count!=1)throw new Exception("Layer plan failed");
        Status("Renderizando dois videos com cortes e loops para tres segundos.");
        var result=CompositeBackground.Export(a,plan,new CompositeSettings { DurationSeconds=3,Height=360,FramesPerSecond=25 },delegate(int percent,string stage){Status(percent+"% "+stage);});
        if(result.Output==null || result.Canceled)throw new Exception("Missing composite output");
        var after=Engine.Analyze(result.Output);if(after.Videos.Count!=1 || !after.Videos[0].Loop)throw new Exception("Output must contain one looping video");
        using(var file=File.OpenRead(result.Output))using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
        {
            var xml=CompositePlan.Read(zip,after.Videos[0].SourcePart);
            if(!xml.Descendants().Any(e=>e.Name.LocalName=="t" && e.Value=="KEEP THIS TEXT EDITABLE"))throw new Exception("Text lost");
            using(var inputStream=zip.GetEntry(after.Videos[0].MediaPart).Open())using(var outputStream=File.Create(Path.Combine(folder,"combined.mp4")))inputStream.CopyTo(outputStream);
        }
        var tools=new ExportOptions { Format="h264",FFmpegPath=Path.Combine(root,"tools","ffmpeg","ffmpeg.exe"),FFprobePath=Path.Combine(root,"tools","ffmpeg","ffprobe.exe") };
        var info=VideoConverter.Probe(Path.Combine(folder,"combined.mp4"),tools,System.Threading.CancellationToken.None);
        if(Math.Abs(info.Duration-3)>.15 || info.Codec!="h264")throw new Exception("Invalid movie");
        if(Hash(path)!=hash)throw new Exception("Original changed");
        Engine.SaveJsonNew(Path.Combine(folder,"result.json"),new { Result=result,Media=info,Plan=plan,OriginalHash=hash });
    }
}
