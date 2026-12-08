using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace PptVideoSeparador
{
    public sealed class CompositeSettings
    {
        public double DurationSeconds { get; set; }
        public int Height { get; set; }
        public int FramesPerSecond { get; set; }
        public CompositeSettings(){DurationSeconds=30;Height=1080;FramesPerSecond=30;}
    }
    public sealed class CompositePlan
    {
        public int Slide { get; set; }
        public string SourcePart { get; set; }
        public List<string> BakedIds { get; set; }
        public List<string> ForegroundIds { get; set; }
        public List<VideoItem> Videos { get; set; }
        public static XElement Read(ZipArchive zip,string part)
        {using(var stream=zip.GetEntry(part).Open())using(var reader=XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null }))return XElement.Load(reader);}
        private static string Id(XElement node)
        {var p=node.Elements().Where(n=>n.Name.LocalName.StartsWith("nv",StringComparison.Ordinal)).SelectMany(n=>n.Elements()).FirstOrDefault(n=>n.Name.LocalName=="cNvPr");return p==null?null:(string)p.Attribute("id");}
        public static CompositePlan Create(Analysis a,IEnumerable<VideoItem> videos)
        {
            Engine.EnsureUnchanged(a);var selected=videos.Distinct().ToList();
            if(selected.Count<2 || selected.Any(v=>!a.Videos.Contains(v) || !v.Available || !v.Embedded) || selected.Select(v=>v.Slide).Distinct().Count()!=1)throw new InvalidOperationException("Selecione pelo menos dois vídeos incorporados do mesmo slide.");
            if(Path.GetExtension(a.Source).ToLowerInvariant()!=".pptx")throw new InvalidOperationException("Para combinar fundos, salve uma cópia da apresentação como .pptx.");
            int number=selected[0].Slide;string part=selected[0].SourcePart;
            if(selected.Any(v=>v.Origin!="Slide" || v.SourcePart!=part) || a.Videos.Any(v=>v.Slide==number && v.Origin!="Slide"))throw new InvalidOperationException("Este slide tem vídeos de mestre/layout. Mova-os para o próprio slide antes de combinar.");
            using(var file=new FileStream(a.Source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
            {
                if(zip.Entries.Any(e=>e.FullName.StartsWith("_xmlsignatures/",StringComparison.Ordinal)))throw new InvalidOperationException("A cópia combinada não aceita apresentações com assinatura digital.");
                var tree=Read(zip,part).Descendants().First(n=>n.Name.LocalName=="spTree");
                var objects=tree.Elements().Where(n=>Id(n)!=null).ToList();var ids=new HashSet<string>(selected.Select(v=>v.ShapeId));
                if(ids.Any(id=>!objects.Any(n=>Id(n)==id)))throw new InvalidOperationException("Há vídeos dentro de grupos. Desagrupe-os no slide antes de combinar este fundo.");
                int last=objects.FindLastIndex(n=>ids.Contains(Id(n)));var baked=objects.Take(last+1).Select(Id).ToList();
                var bakedVideoIds=new HashSet<string>(objects.Take(last+1).SelectMany(n=>n.Descendants()).Where(n=>n.Name.LocalName=="cNvPr").Select(n=>(string)n.Attribute("id")));
                if(a.Videos.Any(v=>v.Slide==number && bakedVideoIds.Contains(v.ShapeId) && !selected.Contains(v)))throw new InvalidOperationException("Há outro vídeo entre as camadas do fundo. Inclua esse vídeo na seleção para conservar a composição.");
                return new CompositePlan { Slide=number,SourcePart=part,Videos=selected,BakedIds=baked,ForegroundIds=objects.Skip(last+1).Select(Id).ToList() };
            }
        }
    }
    public sealed class CompositeResult
    {
        public string Output { get; set; }
        public string Report { get; set; }
        public int Slide { get; set; }
        public int VideosBefore { get; set; }
        public int VideosAfter { get; set; }
        public long SourceBytes { get; set; }
        public long OutputBytes { get; set; }
        public long NewMediaBytes { get; set; }
        public bool Canceled { get; set; }
        public List<string> Warnings { get; set; }
        public CompositeResult(){Warnings=new List<string>();}
    }
    public static class CompositeBackground
    {
        private static void Release(object o){PowerPointRenderer.Release(o);}
        private static string Unique(string path)
        {if(!File.Exists(path) && !Directory.Exists(path))return path;for(int n=2;;n++){string p=Path.Combine(Path.GetDirectoryName(path),Path.GetFileNameWithoutExtension(path)+"_"+n+Path.GetExtension(path));if(!File.Exists(p) && !Directory.Exists(p))return p;}}
        private static object Connect()
        {try{return Marshal.GetActiveObject("PowerPoint.Application");}catch(COMException){var type=Type.GetTypeFromProgID("PowerPoint.Application");if(type==null)throw new InvalidOperationException("Instale o PowerPoint desktop para combinar os vídeos com fidelidade ao slide.");return Activator.CreateInstance(type);}}
        private static void Close(object p)
        {if(p!=null)try{dynamic deck=p;deck.Saved=-1;deck.Close();}catch(COMException){}Release(p);}
        private static void Loop(object shape)
        {dynamic movie=shape;movie.AnimationSettings.PlaySettings.PlayOnEntry=-1;movie.AnimationSettings.PlaySettings.LoopUntilStopped=-1;movie.AnimationSettings.PlaySettings.HideWhileNotPlaying=0;}
        private static void DeleteIds(object shapes,IEnumerable<string> ids)
        {foreach(string id in ids){object shape=PowerPointRenderer.Find(shapes,id);if(shape==null)throw new InvalidDataException("Objeto não localizado na cópia do PowerPoint: "+id);try{dynamic s=shape;s.Delete();}finally{Release(shape);}}}
        private static void NativeRender(Analysis a,CompositePlan plan,string copy,string output,CompositeSettings settings,CancellationToken cancel,Action<int,string> progress)
        {
            object app=null,decks=null,pres=null,slides=null,slide=null,shapes=null,sequence=null;
            try
            {
                app=Connect();dynamic ppt=app;decks=ppt.Presentations;dynamic all=decks;pres=all.Open(copy,-1,0,0);dynamic p=pres;
                slides=p.Slides;dynamic ss=slides;for(int i=(int)ss.Count;i>=1;i--)if(i!=plan.Slide){object other=ss[i];try{dynamic s=other;s.Delete();}finally{Release(other);}}
                slide=ss[1];dynamic current=slide;shapes=current.Shapes;DeleteIds(shapes,plan.ForegroundIds);
                foreach(var video in plan.Videos){object shape=PowerPointRenderer.Find(shapes,video.ShapeId);if(shape==null)throw new InvalidDataException("Vídeo indisponível na cópia do slide.");try{Loop(shape);}finally{Release(shape);}}
                object timeline=current.TimeLine;try{dynamic tl=timeline;sequence=tl.MainSequence;}finally{Release(timeline);}
                dynamic seq=sequence;for(int i=1;i<=(int)seq.Count;i++){object effect=seq[i],timing=null;try{dynamic e=effect;timing=e.Timing;dynamic t=timing;t.TriggerType=2;t.TriggerDelayTime=0f;}finally{Release(timing);Release(effect);}}
                object transition=current.SlideShowTransition;try{dynamic tr=transition;tr.Hidden=0;tr.AdvanceOnClick=0;tr.AdvanceOnTime=-1;tr.AdvanceTime=(float)settings.DurationSeconds;tr.EntryEffect=0;}finally{Release(transition);}
                cancel.ThrowIfCancellationRequested();if(progress!=null)progress(10,"PowerPoint combinando "+plan.Videos.Count+" vídeos em um fundo");
                p.CreateVideo(output,true,(int)Math.Ceiling(settings.DurationSeconds),settings.Height,settings.FramesPerSecond,100);
                var clock=Stopwatch.StartNew();while(true)
                {
                    int status;try{status=(int)p.CreateVideoStatus;}catch(COMException e){if(e.ErrorCode==-2147418111 || e.ErrorCode==-2147417846){Thread.Sleep(500);continue;}throw;}
                    if(status==3)break;if(status==4)throw new InvalidOperationException("O PowerPoint informou falha ao combinar o fundo.");if(status==0 && clock.Elapsed.TotalSeconds>45)throw new InvalidOperationException("O PowerPoint não iniciou a renderização.");
                    if(progress!=null)progress(Math.Min(65,10+(int)(clock.Elapsed.TotalSeconds/Math.Max(1,settings.DurationSeconds)*20)),cancel.IsCancellationRequested?"Aguardando o PowerPoint terminar para cancelar com segurança":"Renderizando fundo único — "+clock.Elapsed.ToString(@"mm\:ss"));Thread.Sleep(500);
                }
                cancel.ThrowIfCancellationRequested();Engine.EnsureUnchanged(a);
            }
            finally{Release(sequence);Release(shapes);Release(slide);Release(slides);Close(pres);Release(decks);Release(app);}
        }
        private static void NativeInsert(CompositePlan plan,string copy,string moviePath)
        {
            object app=null,decks=null,pres=null,slides=null,slide=null,shapes=null,movie=null;
            try
            {
                app=Connect();dynamic ppt=app;decks=ppt.Presentations;dynamic all=decks;pres=all.Open(copy,0,0,0);dynamic p=pres;
                slides=p.Slides;dynamic ss=slides;slide=ss[plan.Slide];dynamic current=slide;shapes=current.Shapes;DeleteIds(shapes,plan.BakedIds);
                dynamic collection=shapes;movie=collection.AddMediaObject2(moviePath,0,-1,0f,0f,(float)p.PageSetup.SlideWidth,(float)p.PageSetup.SlideHeight);dynamic background=movie;background.Name="Fundo combinado ("+plan.Videos.Count+" vídeos)";Loop(movie);background.ZOrder(1);p.Save();
            }
            finally{Release(movie);Release(shapes);Release(slide);Release(slides);Close(pres);Release(decks);Release(app);}
        }
        private static void Sta(Action action)
        {Exception error=null;var thread=new Thread(delegate(){try{action();}catch(Exception e){error=e;}});thread.SetApartmentState(ApartmentState.STA);thread.Start();while(!thread.Join(250)){}if(error is OperationCanceledException)throw error;if(error!=null)throw new InvalidOperationException("Fundo combinado: "+error.Message,error);}
        public static CompositeResult Export(Analysis a,CompositePlan plan,CompositeSettings settings,Action<int,string> progress=null,CancellationToken cancel=default(CancellationToken))
        {
            if(settings.DurationSeconds<.5 || settings.DurationSeconds>3600 || settings.Height<144 || settings.Height>4320 || settings.FramesPerSecond<1 || settings.FramesPerSecond>60)throw new ArgumentException("Duração/resolução do fundo inválida.");
            Engine.EnsureUnchanged(a);var tools=new ExportOptions { Format="h264" };VideoConverter.Prepare(tools,cancel);
            var result=new CompositeResult { Slide=plan.Slide,VideosBefore=plan.Videos.Count,VideosAfter=1,SourceBytes=a.SourceBytes };
            string staging=Path.Combine(Path.GetTempPath(),"PptComposite-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);string copy=Path.Combine(staging,"render.pptx"),render=Path.Combine(staging,"render.mp4"),encoded=Path.Combine(staging,"background.mp4"),tempOutput=null;
            try
            {
                if(progress!=null)progress(1,"Preparando cópia temporária para combinar o fundo");File.Copy(a.Source,copy,false);File.SetAttributes(copy,File.GetAttributes(copy)&~FileAttributes.ReadOnly);PowerPointRenderer.PrepareForRendering(copy,plan.Videos[0]);cancel.ThrowIfCancellationRequested();
                Sta(()=>NativeRender(a,plan,copy,render,settings,cancel,progress));
                if(progress!=null)progress(70,"Comprimindo o fundo combinado sem áudio");
                VideoConverter.Run(tools.FFmpegPath,new[]{"-hide_banner","-nostdin","-loglevel","error","-n","-i",render,"-t",settings.DurationSeconds.ToString(CultureInfo.InvariantCulture),"-map","0:v:0","-an","-c:v","libx264","-preset","medium","-crf","20","-pix_fmt","yuv420p","-movflags","+faststart",encoded},cancel,null);
                var info=VideoConverter.Probe(encoded,tools,cancel);if(info.Codec!="h264" || Math.Abs(info.Duration-settings.DurationSeconds)>Math.Max(.2,2.0/settings.FramesPerSecond))throw new InvalidDataException("A duração do fundo combinado não corresponde à duração escolhida.");
                result.NewMediaBytes=new FileInfo(encoded).Length;string folder=Path.GetDirectoryName(a.Source),name=Engine.SafeName(Path.GetFileNameWithoutExtension(a.Source));
                string final=Unique(Path.Combine(folder,name+"_slide_"+plan.Slide.ToString("D3")+"_fundo_unico.pptx"));tempOutput=Path.Combine(folder,".pptcomp-"+Guid.NewGuid().ToString("N")+".pptx");File.Copy(a.Source,tempOutput,false);File.SetAttributes(tempOutput,File.GetAttributes(tempOutput)&~FileAttributes.ReadOnly);
                if(progress!=null)progress(82,"Recolocando um único vídeo na cópia do PPT");Sta(()=>NativeInsert(plan,tempOutput,encoded));
                var after=Engine.Analyze(tempOutput);int beforeCount=a.Videos.Count(v=>v.Slide==plan.Slide);
                if(after.Videos.Count(v=>v.Slide==plan.Slide)!=beforeCount-plan.Videos.Count+1)throw new InvalidDataException("A cópia não contém a quantidade esperada de vídeos no slide.");
                using(var stream=new FileStream(tempOutput,FileMode.Open,FileAccess.Read))using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
                {var newPart=after.Videos.First(v=>v.Slide==plan.Slide).SourcePart;var ids=new HashSet<string>(CompositePlan.Read(zip,newPart).Descendants().Where(n=>n.Name.LocalName=="cNvPr").Select(n=>(string)n.Attribute("id")));if(plan.ForegroundIds.Any(id=>!ids.Contains(id)))throw new InvalidDataException("Um dos objetos editáveis da frente não foi preservado.");}
                Engine.EnsureUnchanged(a);cancel.ThrowIfCancellationRequested();result.OutputBytes=new FileInfo(tempOutput).Length;File.Move(tempOutput,final);tempOutput=null;result.Output=final;
                result.Warnings.Add("Os vídeos e objetos nas camadas de fundo foram renderizados juntos, sem áudio. Os objetos acima dessa camada continuam editáveis. As animações do fundo começam juntas.");
                result.Warnings.Add("O novo fundo repete a cada "+ClipWindow.Time(settings.DurationSeconds)+". Vídeos de durações diferentes podem apresentar uma emenda visível ao reiniciar o conjunto.");
                if(result.OutputBytes>=result.SourceBytes)result.Warnings.Add("A cópia não ficou menor: o objetivo desta operação é reduzir a quantidade de vídeos simultâneos. Mídias usadas em outros slides podem continuar no arquivo.");
                string report=Unique(Path.Combine(folder,name+"_fundo_unico_relatorio.json"));try{Engine.SaveJsonNew(report,new { Version="1.7.0",Settings=settings,Result=result });result.Report=report;}catch(IOException){result.Warnings.Add("A cópia foi criada, mas não foi possível gravar o relatório.");}
            }
            catch(OperationCanceledException){result.Canceled=true;result.VideosAfter=result.VideosBefore;}
            finally
            {
                if(tempOutput!=null && File.Exists(tempOutput))try{File.Delete(tempOutput);}catch(IOException){}
                foreach(string f in Directory.GetFiles(staging))try{File.Delete(f);}catch(IOException){}catch(UnauthorizedAccessException){}
                try{Directory.Delete(staging,false);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            if(progress!=null)progress(result.Canceled?0:100,result.Canceled?"Combinação cancelada":"Fundo combinado concluído");return result;
        }
    }
}
