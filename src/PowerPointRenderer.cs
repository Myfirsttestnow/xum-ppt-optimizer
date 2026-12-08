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
    public sealed class RenderSettings
    {
        public bool Enabled { get; set; }
        public bool Trim { get; set; }
        public bool Crop { get; set; }
        public bool Rotation { get; set; }
        public bool Colors { get; set; }
        public bool Effects { get; set; }
        public bool MasksAndBorders { get; set; }
        public bool Animations { get; set; }
        public bool Overlays { get; set; }
        public bool Background { get; set; }
        public bool PositionAndSize { get; set; }
        public bool AudioEdits { get; set; }
        public bool AutoClicks { get; set; }
        public double ClickDelay { get; set; }
        public double DurationSeconds { get; set; }
        public int Height { get; set; }
        public int FramesPerSecond { get; set; }
        public RenderSettings()
        {
            Trim=Crop=Rotation=Colors=Effects=MasksAndBorders=Animations=PositionAndSize=AudioEdits=true;
            AutoClicks=true;ClickDelay=0.3;Height=1080;FramesPerSecond=30;
        }
    }
    public static class PowerPointRenderer
    {
        private static bool Is(XElement x,string name){return x.Name.LocalName==name;}
        private static string Attr(XElement x,string name){return x==null?"":(string)x.Attributes().FirstOrDefault(a=>a.Name.LocalName==name)??"";}
        private static XElement Xml(ZipArchive zip,string name)
        {
            var entry=zip.GetEntry(name);if(entry==null)throw new InvalidDataException("Parte ausente: "+name);
            using(var s=entry.Open())using(var r=XmlReader.Create(s,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64L*1024*1024 }))return XElement.Load(r);
        }
        private static void Replace(ZipArchive zip,string part,XElement xml)
        {zip.GetEntry(part).Delete();using(var s=zip.CreateEntry(part).Open())xml.Save(s);}
        private static XElement FindShape(XElement root,string id)
        {return root.Descendants().FirstOrDefault(x=>new[]{"pic","sp","graphicFrame","grpSp"}.Contains(x.Name.LocalName) && x.Elements().Where(e=>e.Name.LocalName.StartsWith("nv",StringComparison.Ordinal)).SelectMany(e=>e.Elements()).Any(e=>Is(e,"cNvPr") && Attr(e,"id")==id));}
        private static void PrepareCopy(string path,VideoItem video,RenderSettings settings)
        {
            using(var file=new FileStream(path,FileMode.Open,FileAccess.ReadWrite))using(var zip=new ZipArchive(file,ZipArchiveMode.Update))
            {
                var types=Xml(zip,"[Content_Types].xml");
                foreach(var part in types.Elements().Where(e=>Attr(e,"PartName")=="/ppt/presentation.xml"))part.SetAttributeValue("ContentType","application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml");
                foreach(var part in types.Elements().Where(e=>Attr(e,"ContentType").IndexOf("vba",StringComparison.OrdinalIgnoreCase)>=0).ToList())part.Remove();
                Replace(zip,"[Content_Types].xml",types);
                var presRels=Xml(zip,"ppt/_rels/presentation.xml.rels");
                foreach(var rel in presRels.Elements().Where(e=>Attr(e,"Type").IndexOf("vba",StringComparison.OrdinalIgnoreCase)>=0).ToList())rel.Remove();
                Replace(zip,"ppt/_rels/presentation.xml.rels",presRels);
                var partXml=Xml(zip,video.SourcePart);var shape=FindShape(partXml,video.ShapeId);
                if(shape==null)throw new InvalidDataException("Não foi possível localizar o objeto de vídeo para renderizar.");
                if(!settings.Trim)foreach(var trim in shape.Descendants().Where(e=>Is(e,"trim")).ToList())trim.Remove();
                if(!settings.Crop)foreach(var crop in shape.Descendants().Where(e=>Is(e,"srcRect")).ToList())crop.Remove();
                if(!settings.Colors)
                    foreach(var blip in shape.Descendants().Where(e=>Is(e,"blip")))foreach(var modifier in blip.Elements().Where(e=>!Is(e,"extLst")).ToList())modifier.Remove();
                if(!settings.Effects)foreach(var effect in shape.Descendants().Where(e=>new[]{"effectLst","effectDag","scene3d","sp3d"}.Contains(e.Name.LocalName)).ToList())effect.Remove();
                if(!settings.Effects)foreach(var reference in shape.Descendants().Where(e=>Is(e,"effectRef")))reference.SetAttributeValue("idx","0");
                var properties=shape.Elements().FirstOrDefault(e=>Is(e,"spPr"));
                if(!settings.MasksAndBorders && properties!=null)
                {
                    foreach(var item in properties.Elements().Where(e=>new[]{"ln","prstGeom","custGeom"}.Contains(e.Name.LocalName)).ToList())item.Remove();
                    properties.Add(new XElement(XName.Get("prstGeom","http://schemas.openxmlformats.org/drawingml/2006/main"),new XAttribute("prst","rect"),new XElement(XName.Get("avLst","http://schemas.openxmlformats.org/drawingml/2006/main"))));
                }
                if(!settings.Rotation)
                {
                    var transforms=shape.Descendants().Where(e=>Is(e,"xfrm")).Concat(shape.Ancestors().Where(g=>Is(g,"grpSp")).SelectMany(g=>g.Elements().Where(pr=>Is(pr,"grpSpPr")).SelectMany(pr=>pr.Elements().Where(t=>Is(t,"xfrm")))));
                    foreach(var transform in transforms)foreach(var attribute in transform.Attributes().Where(a=>new[]{"rot","flipH","flipV"}.Contains(a.Name.LocalName)).ToList())attribute.Remove();
                }
                if(!settings.AudioEdits)
                {
                    foreach(var fade in shape.Descendants().Where(e=>Is(e,"fade")).ToList())fade.Remove();
                    foreach(var node in partXml.Descendants().Where(e=>Is(e,"cMediaNode") && e.Descendants().Any(t=>Is(t,"spTgt") && Attr(t,"spid")==video.ShapeId)))
                    {node.SetAttributeValue("mute","0");node.SetAttributeValue("vol","100000");}
                }
                Replace(zip,video.SourcePart,partXml);
            }
        }
        internal static void PrepareForRendering(string path,VideoItem video){PrepareCopy(path,video,new RenderSettings());}
        internal static void Release(object obj){if(obj!=null && Marshal.IsComObject(obj))try{Marshal.ReleaseComObject(obj);}catch(InvalidComObjectException){}}
        internal static object Find(object collection,string id)
        {
            dynamic shapes=collection;int count=shapes.Count;
            for(int i=1;i<=count;i++)
            {
                object candidate=shapes[i];dynamic shape=candidate;
                if(Convert.ToString(shape.Id,CultureInfo.InvariantCulture)==id)return candidate;
                if((int)shape.Type==6){object children=shape.GroupItems;object found=Find(children,id);Release(children);if(found!=null){Release(candidate);return found;}}
                Release(candidate);
            }
            return null;
        }
        private static bool Contains(object candidate,string id)
        {
            dynamic s=candidate;if(Convert.ToString(s.Id,CultureInfo.InvariantCulture)==id)return true;
            if((int)s.Type!=6)return false;object children=s.GroupItems;object found=Find(children,id);Release(children);bool yes=found!=null;Release(found);return yes;
        }
        private static void Prune(object collection,bool hasTarget,string targetId,bool overlays)
        {
            dynamic shapes=collection;
            for(int i=(int)shapes.Count;i>=1;i--)
            {
                object obj=shapes[i];dynamic s=obj;bool target=hasTarget && Contains(obj,targetId);
                if(target)
                {
                    if((int)s.Type==6){object children=s.GroupItems;Prune(children,true,targetId,overlays);Release(children);}
                }
                else if(!overlays || (int)s.Type==16)s.Delete();
                Release(obj);
            }
        }
        private static double Num(string text){double n;return double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:0;}
        public static void Render(Analysis analysis,VideoItem video,MediaInfo source,string destination,RenderSettings settings,CancellationToken cancel,Action<int,string> progress,List<string> warnings)
        {
            if(settings.Height<144 || settings.Height>4320 || settings.FramesPerSecond<1 || settings.FramesPerSecond>60 || settings.DurationSeconds<0)
                throw new ArgumentException("Configuração de renderização inválida.");
            Exception failure=null;
            var thread=new Thread(delegate()
            {try{RenderSta(analysis,video,source,destination,settings,cancel,progress,warnings);}catch(Exception ex){failure=ex;}});
            thread.SetApartmentState(ApartmentState.STA);thread.Start();
            while(!thread.Join(250)){} // Office rendering cannot be safely aborted by killing a shared PowerPoint process.
            if(failure is OperationCanceledException)throw new OperationCanceledException(cancel);
            if(failure!=null)throw new InvalidOperationException("Renderização pelo PowerPoint: "+failure.Message,failure);
        }
        private static void RenderSta(Analysis analysis,VideoItem video,MediaInfo source,string output,RenderSettings settings,CancellationToken cancel,Action<int,string> progress,List<string> warnings)
        {
            cancel.ThrowIfCancellationRequested();Engine.EnsureUnchanged(analysis);
            string working=Path.Combine(Path.GetTempPath(),"PptVideoRender-"+Guid.NewGuid().ToString("N")+".pptx");
            object app=null,presentations=null,pres=null,slides=null,slide=null,target=null,sequence=null;
            try
            {
                if(progress!=null)progress(0,"Preparando uma cópia para o PowerPoint");
                File.Copy(analysis.Source,working,false);PrepareCopy(working,video,settings);cancel.ThrowIfCancellationRequested();
                try{app=Marshal.GetActiveObject("PowerPoint.Application");}
                catch(COMException){var type=Type.GetTypeFromProgID("PowerPoint.Application");if(type==null)throw new InvalidOperationException("Instale o PowerPoint desktop para renderizar efeitos e animações.");app=Activator.CreateInstance(type);}
                dynamic ppt=app;presentations=ppt.Presentations;dynamic decks=presentations;
                pres=decks.Open(working,-1,0,0);dynamic p=pres;slides=p.Slides;dynamic ss=slides;
                for(int i=(int)ss.Count;i>=1;i--)if(i!=video.Slide){object other=ss[i];dynamic o=other;o.Delete();Release(other);}
                slide=ss[1];dynamic s=slide;object shapes=s.Shapes;
                object layout=s.CustomLayout;dynamic l=layout;object layoutShapes=l.Shapes;
                object master=s.Master;dynamic m=master;object masterShapes=m.Shapes;
                try
                {
                    Prune(shapes,video.Origin=="Slide",video.ShapeId,settings.Overlays);
                    Prune(layoutShapes,video.Origin=="Layout",video.ShapeId,settings.Overlays);
                    Prune(masterShapes,video.Origin=="Slide mestre",video.ShapeId,settings.Overlays);
                    target=Find(video.Origin=="Slide"?shapes:video.Origin=="Layout"?layoutShapes:masterShapes,video.ShapeId);
                }
                finally{Release(shapes);Release(layoutShapes);Release(masterShapes);Release(layout);Release(master);}
                if(target==null)throw new InvalidDataException("O objeto de vídeo não está disponível na cópia do PowerPoint.");
                dynamic movie=target;
                if(!settings.MasksAndBorders)movie.Line.Visible=0;
                object timeline=s.TimeLine;dynamic tl=timeline;sequence=tl.MainSequence;Release(timeline);dynamic seq=sequence;
                if(!settings.Animations)
                {
                    for(int i=(int)seq.Count;i>=1;i--){object effect=seq[i];dynamic e=effect;e.Delete();Release(effect);}
                }
                movie.AnimationSettings.PlaySettings.PlayOnEntry=-1;
                if(!settings.PositionAndSize)
                {
                    double sw=p.PageSetup.SlideWidth,sh=p.PageSetup.SlideHeight;
                    double ratio=source.Width/(double)Math.Max(1,source.Height);double w=Math.Min(sw,sh*ratio),h=w/ratio;
                    movie.LockAspectRatio=0;movie.Left=(float)((sw-w)/2);movie.Top=(float)((sh-h)/2);movie.Width=(float)w;movie.Height=(float)h;
                }
                if(!settings.AudioEdits){movie.MediaFormat.Volume=1.0f;movie.MediaFormat.FadeInDuration=0;movie.MediaFormat.FadeOutDuration=0;}
                double duration=source.Duration-(settings.Trim?(Num(video.TrimStartMs)+Num(video.TrimEndMs))/1000.0:0);
                if(duration<=0)throw new InvalidDataException("A duração do vídeo/corte é inválida.");
                int autoClicks=0;double extra=0;
                if(settings.Animations)
                {
                    for(int i=1;i<=(int)seq.Count;i++)
                    {
                        object effect=seq[i];dynamic e=effect;object timing=e.Timing;dynamic t=timing;
                        if((int)t.TriggerType==1)
                        {
                            if(!settings.AutoClicks)throw new InvalidOperationException("Há animações por clique. Ative Cliques automáticos na renderização ou configure intervalos automáticos no PPT.");
                            t.TriggerType=3;t.TriggerDelayTime=(float)settings.ClickDelay;autoClicks++;
                        }
                        double d=Convert.ToDouble(t.Duration),delay=Convert.ToDouble(t.TriggerDelayTime);
                        if(d>0 && d<3600)extra+=d;if(delay>0 && delay<3600)extra+=delay;
                        Release(timing);Release(effect);
                    }
                }
                if(autoClicks>0)warnings.Add(autoClicks+" animação(ões) por clique foram automatizadas na cópia; os intervalos de clique não existem no vídeo original.");
                duration=settings.DurationSeconds>0?settings.DurationSeconds:duration+extra;
                object transition=s.SlideShowTransition;dynamic tr=transition;tr.Hidden=0;tr.AdvanceOnClick=0;tr.AdvanceOnTime=-1;tr.AdvanceTime=(float)duration;tr.EntryEffect=0;Release(transition);
                if(!settings.Background){s.FollowMasterBackground=0;s.Background.Fill.Solid();s.Background.Fill.ForeColor.RGB=0;}
                if(progress!=null)progress(5,"PowerPoint renderizando ("+duration.ToString("0.0")+" s)");
                p.CreateVideo(output,true,(int)Math.Ceiling(duration),settings.Height,settings.FramesPerSecond,100);
                var watch=Stopwatch.StartNew();int state=0;bool canceledNotice=false;
                while(true)
                {
                    state=(int)p.CreateVideoStatus;if(state==3)break;if(state==4)throw new InvalidOperationException("O PowerPoint informou falha ao criar o vídeo.");
                    if(state==0 && watch.Elapsed.TotalSeconds>45)throw new InvalidOperationException("O PowerPoint não iniciou a exportação de vídeo.");
                    if(cancel.IsCancellationRequested && !canceledNotice){warnings.Add("Cancelamento solicitado durante renderização: o PowerPoint termina a etapa atual antes de liberar a cópia.");canceledNotice=true;}
                    if(progress!=null)progress(Math.Min(90,5+(int)(watch.Elapsed.TotalSeconds/Math.Max(1,duration)*30)),canceledNotice?"Aguardando o PowerPoint concluir para cancelar com segurança":"PowerPoint renderizando — "+watch.Elapsed.ToString(@"mm\:ss"));
                    Thread.Sleep(500);
                }
                if(!File.Exists(output) || new FileInfo(output).Length==0)throw new IOException("O PowerPoint não produziu o vídeo renderizado.");
                cancel.ThrowIfCancellationRequested();Engine.EnsureUnchanged(analysis);
                warnings.Add("Renderizado em quadro de slide, "+settings.Height+"p / "+settings.FramesPerSecond+" fps, usando uma cópia temporária. Outros vídeos do slide foram excluídos dessa cópia.");
            }
            finally
            {
                Release(sequence);Release(target);Release(slide);Release(slides);
                if(pres!=null)try{dynamic p=pres;p.Saved=-1;p.Close();}catch(COMException){}
                Release(pres);Release(presentations);Release(app);
                if(File.Exists(working))try{File.Delete(working);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }
}
