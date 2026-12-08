using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PptVideoSeparador
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if(args.Length>0 && args[0].StartsWith("--",StringComparison.Ordinal))return CommandLine(args);
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(args.Length>0?args[0]:null));return 0;
        }
        public static int CommandLine(string[] args)
        {
            string resultPath=args.Length>=3?args[2]:null;
            try
            {
                if(args.Length<3 || !new[]{"--analyze","--export","--optimize-backgrounds","--replace-in-ppt","--composite-plan","--combine-backgrounds","--picture-advice","--optimize-ppt","--extract-main","--repair-timing"}.Contains(args[0]))
                    throw new ArgumentException("Uso: PptVideoSeparador-2.0.1.exe --analyze arquivo.pptx resultado.json [--advise] | --export arquivo.pptx resultado.json --use-suggestions | --replace-in-ppt arquivo.pptx resultado.json --slides 58 [--format mp4|gif] [--auto-resolution] | --combine-backgrounds arquivo.pptx resultado.json --slides 58 --duration 30");
                var a=Engine.Analyze(args[1]);object report=a;
                if(args[0]=="--repair-timing")
                {
                    int di=Array.IndexOf(args,"--destination");string folder=di>=0?args[di+1]:null;
                    Engine.SaveJsonNew(resultPath,PresentationRepair.CreateCopy(a,folder));return 0;
                }
                int outputWidth=1920,outputHeight=1080,wi=Array.IndexOf(args,"--output-width"),hi=Array.IndexOf(args,"--output-height");
                if(wi>=0){if(wi+1>=args.Length)throw new ArgumentException("Informe a largura de saída.");outputWidth=int.Parse(args[wi+1]);}
                if(hi>=0){if(hi+1>=args.Length)throw new ArgumentException("Informe a altura de saída.");outputHeight=int.Parse(args[hi+1]);}
                if(args[0]=="--analyze" && args.Contains("--advise")){QualityAdvisor.Inspect(a);QualityAdvisor.Recalculate(a,outputWidth,outputHeight);}
                if(args[0]=="--picture-advice"){Engine.SaveJsonNew(resultPath,PictureOptimizer.Inspect(a,outputWidth,outputHeight));return 0;}
                if(args[0]=="--optimize-ppt")
                {
                    var pictures=args.Contains("--videos-only")?new System.Collections.Generic.List<PicturePlan>():PictureOptimizer.Inspect(a,outputWidth,outputHeight);
                    var selected=a.Videos.Where(v=>v.Available && v.Embedded && !args.Contains("--images-only")).ToList();int si=Array.IndexOf(args,"--slides");
                    if(si>=0){var slides=args[si+1].Split(',').Select(int.Parse).ToArray();if(slides.Any(n=>n<1 || n>a.SlideCount))throw new ArgumentException("Slide inexistente.");selected=selected.Where(v=>slides.Contains(v.Slide)).ToList();}
                    var settings=new BackgroundOptions { Format="mp4",PlaybackMode=true,UseRecommendedResolution=true,OutputWidth=outputWidth,OutputHeight=outputHeight,Crf=args.Contains("--balanced")?20:18,FramesPerSecond=args.Contains("--limit-fps-30")?30:60,KeepOnlyUsedSegment=true,RemoveAudio=false,DropMutedAudio=!args.Contains("--keep-muted-audio"),IncludeSharedUses=!args.Contains("--only-selected-uses"),OnlyIfSmaller=true,PicturePlans=pictures,ResizePictures=!args.Contains("--lossless-images"),KeepSourceResolution=args.Contains("--keep-source-resolution") };
                    var result=BackgroundOptimizer.OptimizeSelected(a,selected,settings);Engine.SaveJsonNew(resultPath,result);return result.Errors.Count==0?0:2;
                }
                if(args[0]=="--extract-main")
                {
                    if(!args.Contains("--accept-candidates"))throw new ArgumentException("Use --accept-candidates para aceitar os candidatos na CLI. Na interface, revise a seleção antes de extrair.");
                    foreach(var v in a.Videos){v.Selected=v.MainVideoCandidate;if(v.Selected)v.Category="Tela cheia";}
                    int fi=Array.IndexOf(args,"--format");string format=fi>=0?args[fi+1]:"h264";if(format!="h264" && format!="dxv3")throw new ArgumentException("Escolha h264 ou dxv3.");
                    var result=Engine.Export(a,new ExportOptions { Format=format,ApplyPowerPointEdits=!args.Contains("--keep-entire-media") });Engine.SaveJsonNew(resultPath,new { Analysis=a,Result=result });return result.Errors.Count==0?0:2;
                }
                if(args[0]=="--composite-plan" || args[0]=="--combine-backgrounds")
                {
                    int si=Array.IndexOf(args,"--slides"),slide;
                    if(si<0 || si+1>=args.Length || !int.TryParse(args[si+1],out slide))throw new ArgumentException("Informe um único slide com --slides 58.");
                    var plan=CompositePlan.Create(a,a.Videos.Where(v=>v.Slide==slide));
                    if(args[0]=="--composite-plan"){Engine.SaveJsonNew(resultPath,plan);return 0;}
                    var settings=new CompositeSettings();int di=Array.IndexOf(args,"--duration"),ri=Array.IndexOf(args,"--fps"),hei=Array.IndexOf(args,"--height");
                    if(di>=0)settings.DurationSeconds=double.Parse(args[di+1],System.Globalization.CultureInfo.InvariantCulture);
                    if(ri>=0)settings.FramesPerSecond=int.Parse(args[ri+1]);if(hei>=0)settings.Height=int.Parse(args[hei+1]);
                    Engine.SaveJsonNew(resultPath,CompositeBackground.Export(a,plan,settings));return 0;
                }
                if(args[0]=="--optimize-backgrounds" || args[0]=="--replace-in-ppt")
                {
                    bool generic=args[0]=="--replace-in-ppt";
                    int selection=Array.IndexOf(args,generic?"--slides":"--background-slides");
                    if(selection<0 || selection+1>=args.Length)throw new ArgumentException("Informe explicitamente os slides com "+(generic?"--slides":"--background-slides")+" 1,2,3. Na interface é possível escolher linhas ou um slide inteiro.");
                    var selected=args[selection+1].Split(',').Select(int.Parse).ToArray();
                    if(selected.Any(n=>n<1 || n>a.SlideCount))throw new ArgumentException("Há um slide inexistente na seleção.");
                    if(!generic)foreach(var v in a.Videos){v.Selected=selected.Contains(v.Slide);v.Category=v.Selected?"Fundo":"Vídeo no slide";}
                    var options=new BackgroundOptions { OnlyIfSmaller=!args.Contains("--allow-larger"),RemoveAudio=!args.Contains("--keep-bg-audio"),UseRecommendedResolution=args.Contains("--auto-resolution"),OutputWidth=outputWidth,OutputHeight=outputHeight,Crf=args.Contains("--auto-resolution")?20:26,KeepOnlyUsedSegment=!args.Contains("--keep-entire-media") };
                    int f=Array.IndexOf(args,generic?"--format":"--background-format");if(f>=0 && f+1<args.Length)options.Format=args[f+1];
                    if(generic){options.RemoveAudio=args.Contains("--remove-audio");if(options.Format=="gif"){options.MaxWidth=640;options.MaxHeight=360;options.FramesPerSecond=12;options.OnlyIfSmaller=args.Contains("--only-smaller-media") && !args.Contains("--allow-larger");}}
                    int rate=Array.IndexOf(args,generic?"--fps":"--background-fps");if(rate>=0 && rate+1<args.Length)options.FramesPerSecond=int.Parse(args[rate+1]);
                    var result=generic?BackgroundOptimizer.OptimizeSelected(a,a.Videos.Where(v=>selected.Contains(v.Slide)),options):BackgroundOptimizer.Optimize(a,options);
                    Engine.SaveJsonNew(resultPath,result);return result.Errors.Count==0?0:2;
                }
                if(args[0]=="--export")
                {
                    if(!args.Contains("--use-suggestions"))throw new ArgumentException("Na linha de comando, use --use-suggestions para aceitar explicitamente as sugestões. Na interface, a classificação é manual.");
                    foreach(var v in a.Videos)v.Category=v.SuggestedCategory;
                    string format="original";
                    int formatIndex=Array.IndexOf(args,"--format");
                    if(formatIndex>=0){if(formatIndex+1>=args.Length)throw new ArgumentException("Informe original, h264 ou dxv3 após --format.");format=args[formatIndex+1];}
                    var settings=new RenderSettings { Enabled=args.Contains("--render-ppt"),Overlays=args.Contains("--keep-overlays"),Background=args.Contains("--keep-background") };
                    int durationIndex=Array.IndexOf(args,"--duration");
                    if(durationIndex>=0){if(durationIndex+1>=args.Length)throw new ArgumentException("Informe a duração após --duration.");settings.DurationSeconds=double.Parse(args[durationIndex+1],System.Globalization.CultureInfo.InvariantCulture);}
                    var exported=Engine.Export(a,new ExportOptions { Subfolders=args.Contains("--subfolders"),Format=format,ApplyPowerPointEdits=args.Contains("--apply-ppt-edits"),Render=settings });report=new { Analysis=a,Result=exported };
                    Engine.SaveJsonNew(resultPath,report);return exported.Errors.Count==0?0:2;
                }
                Engine.SaveJsonNew(resultPath,report);return 0;
            }
            catch(Exception ex)
            {
                if(resultPath!=null && !File.Exists(resultPath))try{Engine.SaveJsonNew(resultPath,new { Error=ex.Message,Type=ex.GetType().FullName });}catch(Exception){}
                return 1;
            }
        }
    }
}
