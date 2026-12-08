using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace PptVideoSeparador
{
    public sealed class BackgroundOptions
    {
        public string Format { get; set; }
        public int MaxWidth { get; set; }
        public int MaxHeight { get; set; }
        public int FramesPerSecond { get; set; }
        public int Crf { get; set; }
        public bool RemoveAudio { get; set; }
        public bool OnlyIfSmaller { get; set; }
        public bool LoopGif { get; set; }
        public bool UseRecommendedResolution { get; set; }
        public int OutputWidth { get; set; }
        public int OutputHeight { get; set; }
        public bool KeepOnlyUsedSegment { get; set; }
        public bool PlaybackMode { get; set; }
        public bool IncludeSharedUses { get; set; }
        public bool DropMutedAudio { get; set; }
        public bool KeepSourceResolution { get; set; }
        public List<PicturePlan> PicturePlans { get; set; }
        public bool ResizePictures { get; set; }
        public BackgroundOptions(){Format="mp4";MaxWidth=1280;MaxHeight=720;FramesPerSecond=24;Crf=26;RemoveAudio=true;OnlyIfSmaller=true;LoopGif=true;OutputWidth=1920;OutputHeight=1080;KeepOnlyUsedSegment=true;}
    }
    public sealed class BackgroundChange
    {
        public int[] Slides { get; set; }
        public string ObjectName { get; set; }
        public string OldMedia { get; set; }
        public string NewMedia { get; set; }
        public long OriginalBytes { get; set; }
        public long NewBytes { get; set; }
        public string Status { get; set; }
        public string Detail { get; set; }
        public ResolutionAdvice Recommendation { get; set; }
        public ClipWindow TimeWindow { get; set; }
        public bool OriginalMediaRetained { get; set; }
        public int[] OtherSlidesUsingOriginal { get; set; }
    }
    public sealed class BackgroundResult
    {
        public string Source { get; set; }
        public string Output { get; set; }
        public string Report { get; set; }
        public long OriginalBytes { get; set; }
        public long OutputBytes { get; set; }
        public int ReplacedObjects { get; set; }
        public bool Canceled { get; set; }
        public List<BackgroundChange> Changes { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Errors { get; set; }
        public List<PictureChange> PictureChanges { get; set; }
        public int ReplacedPictures { get; set; }
        public List<string> RepairedTimingParts { get; set; }
        public BackgroundResult(){Changes=new List<BackgroundChange>();Warnings=new List<string>();Errors=new List<string>();PictureChanges=new List<PictureChange>();RepairedTimingParts=new List<string>();}
    }
    internal sealed class OptimizedMedia
    {
        public string Path,Part;
        public long Length;
        public ClipWindow TimeWindow;
    }
    public static class BackgroundOptimizer
    {
        private const string R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string A="http://schemas.openxmlformats.org/drawingml/2006/main";
        private const string P="http://schemas.openxmlformats.org/presentationml/2006/main";
        private const string Relationships="http://schemas.openxmlformats.org/package/2006/relationships";
        private static bool Is(XElement x,string name){return x.Name.LocalName==name;}
        private static string Attr(XElement x,string name){return x==null?"":(string)x.Attributes().FirstOrDefault(a=>a.Name.LocalName==name)??"";}
        private static bool RelationshipAttribute(XAttribute attr){return attr.Name.NamespaceName.EndsWith("/relationships",StringComparison.Ordinal);}
        private static string Key(VideoItem v){return v.SourcePart+"|"+v.ShapeId;}
        private static string RelPart(string part)
        {int slash=part.LastIndexOf('/');return part.Substring(0,slash+1)+"_rels/"+part.Substring(slash+1)+".rels";}
        private static string SourceOfRels(string rel)
        {int n=rel.LastIndexOf("/_rels/",StringComparison.Ordinal);return n<0?"":rel.Substring(0,n+1)+rel.Substring(n+7,rel.Length-n-12);}
        private static string Resolve(string source,string target)
        {var u=new Uri(new Uri("https://ppt.local/"+source),target.Replace('\\','/'));if(u.Host!="ppt.local")throw new InvalidDataException("Destino interno inválido.");return Uri.UnescapeDataString(u.AbsolutePath.TrimStart('/'));}
        private static string Relative(string source,string target)
        {return new Uri("https://ppt.local/"+source).MakeRelativeUri(new Uri("https://ppt.local/"+target)).ToString();}
        private static XElement Load(ZipArchive zip,string part,Dictionary<string,XElement> changed=null)
        {
            XElement modified;if(changed!=null && changed.TryGetValue(part,out modified))return modified;
            var entry=zip.GetEntry(part);if(entry==null)throw new InvalidDataException("Parte ausente: "+part);
            using(var stream=entry.Open())using(var reader=XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64L*1024*1024 }))return XElement.Load(reader);
        }
        private static XElement FindShape(XElement root,string id)
        {
            return root.Descendants().FirstOrDefault(x=>Is(x,"pic") && x.Elements().Where(n=>n.Name.LocalName.StartsWith("nv",StringComparison.Ordinal)).SelectMany(n=>n.Elements()).Any(n=>Is(n,"cNvPr") && Attr(n,"id")==id));
        }
        private static string NewId(XElement rels,string suffix)
        {int n=1;string id;do{id="rIdPptBg"+suffix+n++;}while(rels.Elements().Any(r=>Attr(r,"Id")==id));return id;}
        private static string AddRel(XElement rels,string part,string media,string type)
        {
            string id=NewId(rels,type);string relationshipType=type=="media"?"http://schemas.microsoft.com/office/2007/relationships/media":R+"/"+type;
            rels.Add(new XElement(XName.Get("Relationship",Relationships),new XAttribute("Id",id),new XAttribute("Type",relationshipType),new XAttribute("Target",Relative(part,media))));return id;
        }
        private static string Unique(string path)
        {if(!File.Exists(path) && !Directory.Exists(path))return path;string dir=Path.GetDirectoryName(path),name=Path.GetFileNameWithoutExtension(path),ext=Path.GetExtension(path);for(int n=2;;n++){string p=Path.Combine(dir,name+"_"+n+ext);if(!File.Exists(p) && !Directory.Exists(p))return p;}}
        private static double Number(string text){double n;return double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:0;}
        private static double Rate(string text){var parts=text.Split('/');return parts.Length==2 && Number(parts[1])>0?Number(parts[0])/Number(parts[1]):Number(text);}
        private static string F(double value){return value.ToString("0.#########",CultureInfo.InvariantCulture);}
        private static void Copy(Stream input,Stream output,CancellationToken cancel)
        {byte[] buffer=new byte[1024*1024];int read;while((read=input.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();output.Write(buffer,0,read);}}
        private static ClipWindow Encode(string input,string output,VideoItem clip,BackgroundOptions options,ExportOptions tools,CancellationToken cancel,Action<int,string> progress,List<string> warnings)
        {
            var source=VideoConverter.Probe(input,tools,cancel);clip.OriginalMedia=source;
            var span=ClipWindow.From(clip,source.Duration,options.KeepOnlyUsedSegment);double duration=span.UsedSeconds;
            if(source.HasAlpha)warnings.Add("A origem "+clip.Name+" pode conter alpha. A otimização escolhida não preserva transparência de vídeo.");
            double fps=Rate(source.FrameRate);fps=fps>0?Math.Min(fps,options.FramesPerSecond):options.FramesPerSecond;
            string filters="scale=w='min(iw,"+options.MaxWidth+")':h='min(ih,"+options.MaxHeight+")':force_original_aspect_ratio=decrease:force_divisible_by=2,fps="+F(fps);
            var common=new List<string>{"-hide_banner","-nostdin","-loglevel","error","-n"};
            if(span.StartSeconds>0)common.AddRange(new[]{"-ss",F(span.StartSeconds)});common.AddRange(new[]{"-i",input});
            if(span.Applied)filters="trim=duration="+F(duration)+",setpts=PTS-STARTPTS,"+filters;
            if(options.Format=="gif")
            {
                string palette=output+".palette.png";
                try
                {
                    VideoConverter.Run(tools.FFmpegPath,common.Concat(new[]{"-an","-vf",filters+",palettegen=max_colors=128:stats_mode=diff","-frames:v","1","-update","1",palette}),cancel,null);
                    var args=new List<string>(common);args.AddRange(new[]{"-i",palette});
                    args.AddRange(new[]{"-an","-filter_complex","[0:v]"+filters+"[v];[v][1:v]paletteuse=dither=bayer:bayer_scale=3","-fps_mode","passthrough","-loop",options.LoopGif?"0":"-1","-progress","pipe:1",output});
                    VideoConverter.Run(tools.FFmpegPath,args,cancel,delegate(string line){if(progress!=null && line.StartsWith("out_time_us="))progress((int)Math.Min(99,Number(line.Substring(12))/1000000.0/Math.Max(.01,duration)*100),"Criando GIF");});
                }
                finally{if(File.Exists(palette))File.Delete(palette);}
            }
            else
            {
                common.AddRange(new[]{"-map","0:v:0","-vf",filters,"-c:v","libx264","-preset","medium","-crf",options.Crf.ToString(CultureInfo.InvariantCulture),"-pix_fmt","yuv420p"});
                if(options.RemoveAudio)common.Add("-an");else {common.AddRange(new[]{"-map","0:a?","-c:a","aac","-b:a","128k"});if(span.Applied)common.AddRange(new[]{"-af","atrim=duration="+F(duration)+",asetpts=PTS-STARTPTS"});}
                common.AddRange(new[]{"-sn","-dn","-movflags","+faststart","-progress","pipe:1",output});
                VideoConverter.Run(tools.FFmpegPath,common,cancel,delegate(string line){if(progress!=null && line.StartsWith("out_time_us="))progress((int)Math.Min(99,Number(line.Substring(12))/1000000.0/Math.Max(.01,duration)*100),"Comprimindo vídeo");});
            }
            // A larger candidate will never be published when this guard is enabled.
            // Report its size without relying on duration metadata of very large GIFs.
            if(options.OnlyIfSmaller && new FileInfo(output).Length>=clip.Bytes)return span;
            if(options.Format=="gif" && new FileInfo(output).Length>int.MaxValue)throw new InvalidDataException("O GIF gerado supera 2 GB. Use um trecho menor ou MP4 para recolocar no PPT.");
            var result=VideoConverter.Probe(output,tools,cancel);
            if(result.Codec!=(options.Format=="gif"?"gif":"h264"))throw new InvalidDataException("O codec do vídeo convertido está incorreto.");
            if(result.Width>options.MaxWidth || result.Height>options.MaxHeight || result.Width<=0 || result.Height<=0)throw new InvalidDataException("A resolução do vídeo convertido está incorreta.");
            if(duration>0 && Math.Abs(result.Duration-duration)>Math.Max(.2,duration*.01))throw new InvalidDataException("A duração convertida não confere: esperado "+F(duration)+" s; encontrado "+F(result.Duration)+" s. A troca foi cancelada.");
            if(options.Format=="mp4" && !options.RemoveAudio && result.AudioTracks!=source.AudioTracks)throw new InvalidDataException("As faixas de áudio do vídeo não foram preservadas.");
            return span;
        }
        private static void ReplaceShape(XElement root,XElement shape,XElement rels,VideoItem clip,OptimizedMedia media,BackgroundOptions options)
        {
            var blip=shape.Descendants().FirstOrDefault(n=>Is(n,"blip"));
            if(blip==null)throw new InvalidDataException("O objeto de vídeo não tem imagem de referência.");
            if(options.Format=="mp4")
            {
                string videoId=AddRel(rels,clip.SourcePart,media.Part,"video");
                string mediaId=AddRel(rels,clip.SourcePart,media.Part,"media");
                foreach(var reference in shape.Descendants().Where(n=>Is(n,"videoFile") || Is(n,"quickTimeFile")).ToList())
                    reference.ReplaceWith(new XElement(XName.Get("videoFile",A),new XAttribute(XName.Get("link",R),videoId)));
                foreach(var reference in shape.Descendants().Where(n=>Is(n,"media")))
                {foreach(var attr in reference.Attributes().Where(RelationshipAttribute).ToList())attr.Remove();reference.SetAttributeValue(XName.Get("embed",R),mediaId);}
                if(options.KeepOnlyUsedSegment && media.TimeWindow!=null && media.TimeWindow.Applied)
                {
                    if(shape.Descendants().Any(n=>Is(n,"bmkLst") && n.HasElements))throw new InvalidDataException("Este vídeo usa bookmarks. Desative Manter só o trecho usado para preservar sua linha de tempo, ou renderize pelo PowerPoint.");
                    foreach(var cmd in root.Descendants().Where(n=>Is(n,"cmd") && n.Descendants().Any(t=>Is(t,"spTgt") && Attr(t,"spid")==clip.ShapeId)))
                    {
                        string command=Attr(cmd,"cmd");
                        if(command.StartsWith("playFrom(",StringComparison.OrdinalIgnoreCase))
                        {double time;if(!double.TryParse(command.Substring(9).TrimEnd(')'),NumberStyles.Float,CultureInfo.InvariantCulture,out time) || time!=0)throw new InvalidDataException("Este vídeo usa início de reprodução interativo. Conserve a mídia completa ou renderize pelo PowerPoint.");}
                    }
                    foreach(var trim in shape.Descendants().Where(n=>Is(n,"trim")).ToList())trim.Remove();
                }
                // Existing loop, volume, layers, position and animation nodes remain in the PPT.
            }
            else
            {
                var toRemove=root.Descendants().Where(n=>(Is(n,"video") || Is(n,"cmd")) && n.Descendants().Any(t=>Is(t,"spTgt") && Attr(t,"spid")==clip.ShapeId)).ToList();
                var timeIds=new HashSet<string>(toRemove.SelectMany(n=>n.Descendants()).Where(n=>Is(n,"cTn")).Select(n=>Attr(n,"id")));
                if(root.Descendants().Any(n=>Is(n,"tn") && timeIds.Contains(Attr(n,"val"))) || shape.Descendants().Any(n=>Is(n,"bmkLst") && n.HasElements))
                    throw new InvalidDataException("Este vídeo usa bookmarks ou sincronização com outros eventos. Use MP4 para manter esses recursos.");
                string imageId=AddRel(rels,clip.SourcePart,media.Part,"image");
                foreach(var attr in blip.Attributes().Where(RelationshipAttribute).ToList())attr.Remove();blip.SetAttributeValue(XName.Get("embed",R),imageId);
                foreach(var item in shape.Descendants().Where(n=>Is(n,"videoFile") || Is(n,"quickTimeFile") || Is(n,"media")).ToList())item.Remove();
                foreach(var item in shape.Descendants().Where(n=>Is(n,"hlinkClick") && Attr(n,"action")=="ppaction://media").ToList())item.Remove();
                TimingRepair.RemoveActions(root,toRemove);
                // Only extension-list wrappers may be empty. a:xfrm/a:ext stores the object's size.
                foreach(var empty in shape.Descendants().Where(n=>Is(n,"ext") && n.Parent!=null && Is(n.Parent,"extLst") && !n.HasElements).ToList())empty.Remove();
                foreach(var empty in shape.Descendants().Where(n=>Is(n,"extLst") && !n.HasElements).ToList())empty.Remove();
                foreach(var control in root.Descendants().Where(n=>Is(n,"control") && Attr(n,"spid")==clip.ShapeId).ToList())control.Remove();
            }
            var used=new HashSet<string>(root.DescendantsAndSelf().Attributes().Where(RelationshipAttribute).Select(a=>a.Value));
            foreach(var rel in rels.Elements().Where(r=>!used.Contains(Attr(r,"Id")) && new[]{"video","media","image"}.Any(t=>Attr(r,"Type").EndsWith("/"+t,StringComparison.Ordinal))).ToList())rel.Remove();
        }
        public static BackgroundResult Optimize(Analysis a,BackgroundOptions options,Action<int,string> progress=null,CancellationToken cancel=default(CancellationToken))
        {return OptimizeSelected(a,a.Videos.Where(v=>v.Selected && v.Category=="Fundo"),options,progress,cancel);}
        public static BackgroundResult OptimizeSelected(Analysis a,IEnumerable<VideoItem> videos,BackgroundOptions options,Action<int,string> progress=null,CancellationToken cancel=default(CancellationToken))
        {
            Engine.EnsureUnchanged(a);
            if(!new[]{"mp4","gif"}.Contains(options.Format) || options.MaxWidth<32 || options.MaxWidth>7680 || options.MaxHeight<32 || options.MaxHeight>4320 || options.FramesPerSecond<1 || options.FramesPerSecond>60 || options.Crf<16 || options.Crf>35)throw new ArgumentException("Configuração de otimização inválida.");
            var selected=videos.Distinct().ToList();
            if(selected.Any(v=>!a.Videos.Contains(v)))throw new InvalidOperationException("A seleção não pertence à análise atual. Analise o PPT novamente.");
            if(options.IncludeSharedUses && selected.Count>0){var parts=new HashSet<string>(selected.Select(v=>v.MediaPart));selected=a.Videos.Where(v=>v.Available && v.Embedded && parts.Contains(v.MediaPart)).ToList();}
            var picturePlans=(options.PicturePlans??new List<PicturePlan>()).Where(p=>p.Selected).ToList();
            if(picturePlans.Any(p=>!a.Pictures.Any(i=>i.MediaPart==p.MediaPart)))throw new InvalidOperationException("A seleção de imagens não pertence à análise atual.");
            if(selected.Count==0 && picturePlans.Count==0)throw new InvalidOperationException("Selecione vídeos ou imagens para otimizar.");
            if(selected.Any(v=>!v.Available || !v.Embedded))throw new InvalidOperationException("Incorpore no PPT os vídeos vinculados/online antes de converter e recolocar.");
            var groups=selected.GroupBy(Key).ToList();
            foreach(var group in groups)if(a.Videos.Any(v=>Key(v)==group.Key && !selected.Contains(v)))throw new InvalidOperationException("O objeto de mestre/layout '"+group.First().Name+"' é compartilhado. Selecione todas as aparições desse mesmo objeto antes de substituí-lo.");
            var tools=new ExportOptions { Format="h264" };VideoConverter.Prepare(tools,cancel);
            if(options.UseRecommendedResolution)QualityAdvisor.Inspect(a,progress,cancel,selected);
            var result=new BackgroundResult { Source=a.Source,OriginalBytes=a.SourceBytes };
            if(options.Format=="gif")result.Warnings.Add("GIF não mantém áudio, pausa, comandos de vídeo ou sincronização com bookmarks. O recorte de tempo é aplicado ao GIF; a repetição usa a opção escolhida. Confira a reprodução no PowerPoint desktop.");
            string staging=Path.Combine(Path.GetTempPath(),"PptBg-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
            string tempOutput=null;
            try
            {
                var changed=new Dictionary<string,XElement>();var newMedia=new Dictionary<string,string>();var candidates=new Dictionary<string,OptimizedMedia>();var obsolete=new HashSet<string>();
                using(var sourceFile=new FileStream(a.Source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var zip=new ZipArchive(sourceFile,ZipArchiveMode.Read))
                {
                    if(zip.Entries.Any(e=>e.FullName.StartsWith("_xmlsignatures/",StringComparison.Ordinal)))throw new InvalidOperationException("Esta apresentação tem assinatura digital. A substituição de mídia invalidaria a assinatura; use uma cópia sem assinatura.");
                    if(Load(zip,"ppt/presentation.xml").Name.NamespaceName!=P)throw new InvalidOperationException("Para otimizar, salve uma cópia como Apresentação do PowerPoint (.pptx) no formato padrão. O formato Strict Open XML não é suportado para substituição de mídia.");
                    var contentTypes=Load(zip,"[Content_Types].xml");
                    for(int i=0;i<groups.Count;i++)
                    {
                        cancel.ThrowIfCancellationRequested();var group=groups[i];var clip=group.First();int itemIndex=i;
                        var change=new BackgroundChange { Slides=group.Select(v=>v.Slide).Distinct().ToArray(),ObjectName=clip.Name,OldMedia=clip.MediaPart,OriginalBytes=clip.Bytes };
                        result.Changes.Add(change);
                        try
                        {
                            BackgroundOptions settings=options;
                            if(options.UseRecommendedResolution)
                            {
                                var plans=group.Select(v=>QualityAdvisor.Calculate(a,v,options.OutputWidth,options.OutputHeight,options.PlaybackMode)).ToList();
                                if(plans.Any(p=>p==null) || group.Any(v=>v.OriginalMedia==null || QualityAdvisor.Rate(v.OriginalMedia.FrameRate)<=0))throw new InvalidOperationException("Não foi possível recomendar resolução/FPS para este vídeo. Confira a origem ou escolha uma resolução manual.");
                                change.Recommendation=plans.OrderByDescending(p=>(long)p.Width*p.Height).First();
                                int width=plans.Max(p=>p.Width),height=plans.Max(p=>p.Height);
                                if(options.KeepSourceResolution){width=group.Max(v=>v.OriginalMedia.Width);height=group.Max(v=>v.OriginalMedia.Height);}
                                if(width>8192 || height>8192)throw new InvalidOperationException("A recomendação supera 8192 pixels. Conserve a mídia original ou escolha um limite manual.");
                                if(options.PlaybackMode && group.Any(v=>v.OriginalMedia.NeedsColorPreservation))
                                {change.Status="Mantido";change.Detail="Possível transparência, HDR, mais de 8 bits ou gama ampla: original preservado para evitar alterar cores.";result.Warnings.Add("Slide "+clip.Slide+": "+change.Detail);continue;}
                                double rate=plans.Max(p=>p.FrameRate);if(options.Format=="gif" || options.PlaybackMode)rate=Math.Min(rate,options.FramesPerSecond);
                                settings=new BackgroundOptions { Format=options.Format,MaxWidth=width,MaxHeight=height,FramesPerSecond=(int)Math.Ceiling(rate),Crf=options.Crf,RemoveAudio=options.RemoveAudio || (options.DropMutedAudio && group.All(v=>v.Muted)),OnlyIfSmaller=options.OnlyIfSmaller,LoopGif=options.LoopGif,KeepOnlyUsedSegment=options.KeepOnlyUsedSegment };
                            }
                            string key=clip.MediaPart+"|"+settings.MaxWidth+"x"+settings.MaxHeight+"|"+settings.FramesPerSecond+"|"+settings.RemoveAudio+(settings.KeepOnlyUsedSegment?"|"+clip.TrimStartMs+"|"+clip.TrimEndMs:"");OptimizedMedia candidate;
                            if(!candidates.TryGetValue(key,out candidate))
                            {
                                string input=Path.Combine(staging,Guid.NewGuid().ToString("N")+clip.Extension),output=Path.Combine(staging,Guid.NewGuid().ToString("N")+"."+options.Format);
                                using(var src=zip.GetEntry(clip.MediaPart).Open())using(var dest=new FileStream(input,FileMode.CreateNew,FileAccess.Write))Copy(src,dest,cancel);
                                var span=Encode(input,output,clip,settings,tools,cancel,delegate(int pct,string stage){if(progress!=null)progress((int)((itemIndex+pct/100.0)*80/groups.Count),stage+" - slide "+clip.Slide+" ("+(itemIndex+1)+"/"+groups.Count+")");},result.Warnings);
                                candidate=new OptimizedMedia { Path=output,Part="ppt/media/pptBg_"+Guid.NewGuid().ToString("N")+"."+options.Format,Length=new FileInfo(output).Length,TimeWindow=span };candidates[key]=candidate;
                            }
                            change.NewBytes=candidate.Length;change.TimeWindow=candidate.TimeWindow;
                            if(options.OnlyIfSmaller && candidate.Length>=clip.Bytes){change.Status="Mantido";change.Detail="O arquivo convertido não ficou menor que a mídia original.";continue;}
                            var root=new XElement(Load(zip,clip.SourcePart,changed));var rels=new XElement(Load(zip,RelPart(clip.SourcePart),changed));var shape=FindShape(root,clip.ShapeId);
                            if(shape==null)throw new InvalidDataException("Objeto de vídeo não localizado na estrutura do PPT.");
                            if(shape.Ancestors().Any(n=>Is(n,"AlternateContent")))throw new InvalidDataException("Este objeto tem representações alternativas do Office. A substituição automática foi omitida para preservar compatibilidade.");
                            ReplaceShape(root,shape,rels,clip,candidate,options);
                            changed[clip.SourcePart]=root;changed[RelPart(clip.SourcePart)]=rels;newMedia[candidate.Part]=candidate.Path;
                            if(!contentTypes.Elements().Any(t=>Attr(t,"PartName")=="/"+candidate.Part))contentTypes.Add(new XElement(contentTypes.Name.Namespace+"Override",new XAttribute("PartName","/"+candidate.Part),new XAttribute("ContentType",options.Format=="gif"?"image/gif":"video/mp4")));
                            obsolete.Add(clip.MediaPart);if(options.Format=="gif" && clip.PosterPart!=null)obsolete.Add(clip.PosterPart);
                            change.NewMedia=candidate.Part;change.Status="Substituído";change.Detail=options.Format=="gif"?"GIF animado incorporado na mesma camada; controles de vídeo removidos.":"H.264 incorporado; posição, camada e configurações do objeto preservadas.";result.ReplacedObjects++;
                        }
                        catch(OperationCanceledException){throw;}
                        catch(Exception ex){change.Status="Erro";change.Detail=ex.Message;result.Errors.Add("Slide "+clip.Slide+": "+ex.Message);}
                    }
                    foreach(var plan in picturePlans)
                    {
                        cancel.ThrowIfCancellationRequested();
                        try
                        {
                            if(progress!=null)progress(75,"Otimizando imagem dos slides "+string.Join(",",plan.Slides));
                            var image=PictureOptimizer.Convert(zip,plan,options.ResizePictures,staging,tools,cancel);result.PictureChanges.Add(image);
                            if(image.Status!="Substituída")continue;
                            foreach(var entry in zip.Entries.Where(e=>e.FullName.EndsWith(".rels",StringComparison.Ordinal)))
                            {
                                string source=SourceOfRels(entry.FullName);var relationships=new XElement(Load(zip,entry.FullName,changed));bool modified=false;
                                foreach(var rel in relationships.Elements().Where(r=>Attr(r,"TargetMode")!="External" && Resolve(source,Attr(r,"Target"))==image.OldMedia))
                                {rel.SetAttributeValue("Target",Relative(source,image.NewMedia));modified=true;}
                                if(modified)changed[entry.FullName]=relationships;
                            }
                            newMedia[image.NewMedia]=image.Path;obsolete.Add(image.OldMedia);contentTypes.Add(new XElement(contentTypes.Name.Namespace+"Override",new XAttribute("PartName","/"+image.NewMedia),new XAttribute("ContentType",image.ContentType)));result.ReplacedPictures++;
                        }
                        catch(OperationCanceledException){throw;}
                        catch(Exception ex){result.PictureChanges.Add(new PictureChange { OldMedia=plan.MediaPart,Slides=plan.Slides,OriginalBytes=plan.Bytes,Status="Erro",Detail=ex.Message });result.Errors.Add("Imagem: "+ex.Message);}
                    }
                    foreach(var entry in zip.Entries.Where(e=>e.FullName.StartsWith("ppt/",StringComparison.Ordinal) && e.FullName.EndsWith(".xml",StringComparison.Ordinal)))
                    {
                        cancel.ThrowIfCancellationRequested();var root=new XElement(Load(zip,entry.FullName,changed));
                        if(TimingRepair.CleanLegacy(root)>0)
                        {changed[entry.FullName]=root;result.RepairedTimingParts.Add(entry.FullName);result.Warnings.Add("Corrigidos controles vazios de video de uma conversao anterior: "+entry.FullName+". As demais animacoes foram preservadas.");}
                    }
                    if(result.ReplacedObjects>0 || result.ReplacedPictures>0 || result.RepairedTimingParts.Count>0)
                    {
                        var referenced=new HashSet<string>();
                        foreach(var entry in zip.Entries.Where(e=>e.FullName.EndsWith(".rels",StringComparison.Ordinal)))
                        {
                            string source=SourceOfRels(entry.FullName);
                            foreach(var rel in Load(zip,entry.FullName,changed).Elements().Where(r=>Attr(r,"TargetMode")!="External"))referenced.Add(Resolve(source,Attr(rel,"Target")));
                        }
                        var removed=new HashSet<string>(obsolete.Where(part=>!referenced.Contains(part)));
                        foreach(var change in result.Changes.Where(c=>c.Status=="Substituído"))
                        {
                            change.OriginalMediaRetained=referenced.Contains(change.OldMedia);
                            change.OtherSlidesUsingOriginal=a.Videos.Where(v=>v.MediaPart==change.OldMedia && !selected.Contains(v)).Select(v=>v.Slide).Distinct().OrderBy(n=>n).ToArray();
                            if(change.OriginalMediaRetained)result.Warnings.Add("Slide "+string.Join(",",change.Slides)+": convertido. O vídeo original continua no PPT"+(change.OtherSlidesUsingOriginal.Length>0?" porque também é usado no(s) slide(s) "+string.Join(", ",change.OtherSlidesUsingOriginal):" porque ainda há referências a ele")+". Isso pode aumentar o tamanho total da cópia.");
                        }
                        foreach(var ov in contentTypes.Elements().Where(e=>removed.Contains(Attr(e,"PartName").TrimStart('/'))).ToList())ov.Remove();changed["[Content_Types].xml"]=contentTypes;
                        string folder=Path.GetDirectoryName(a.Source),name=Engine.SafeName(Path.GetFileNameWithoutExtension(a.Source));
                        string final=Unique(Path.Combine(folder,name+(options.PlaybackMode?"_otimizado":"_videos_"+options.Format)+Path.GetExtension(a.Source)));
                        tempOutput=Path.Combine(folder,".pptbg-"+Guid.NewGuid().ToString("N")+Path.GetExtension(a.Source));
                        if(progress!=null)progress(82,"Montando a cópia da apresentação");
                        using(var outFile=new FileStream(tempOutput,FileMode.CreateNew,FileAccess.Write))using(var targetZip=new ZipArchive(outFile,ZipArchiveMode.Create))
                        {
                            int count=0;
                            foreach(var entry in zip.Entries)
                            {
                                cancel.ThrowIfCancellationRequested();if(removed.Contains(entry.FullName))continue;
                                var dest=targetZip.CreateEntry(entry.FullName,CompressionLevel.Optimal);XElement xml;
                                using(var stream=dest.Open())
                                {if(changed.TryGetValue(entry.FullName,out xml))xml.Save(stream);else using(var input=entry.Open())Copy(input,stream,cancel);}
                                count++;if(progress!=null && count%20==0)progress(82+(int)(12.0*count/zip.Entries.Count),"Salvando a cópia otimizada");
                            }
                            foreach(var media in newMedia)using(var input=new FileStream(media.Value,FileMode.Open,FileAccess.Read))using(var output=targetZip.CreateEntry(media.Key,CompressionLevel.Optimal).Open())Copy(input,output,cancel);
                        }
                        if(progress!=null)progress(96,"Conferindo mídias e relacionamentos");
                        using(var f=new FileStream(tempOutput,FileMode.Open,FileAccess.Read))using(var check=new ZipArchive(f,ZipArchiveMode.Read))
                        {
                            foreach(var media in newMedia)if(check.GetEntry(media.Key)==null)throw new InvalidDataException("A cópia não contém uma das mídias convertidas.");
                            foreach(var part in changed.Where(p=>!p.Key.EndsWith(".rels") && p.Key!="[Content_Types].xml"))
                            {
                                var ids=new HashSet<string>(Load(check,RelPart(part.Key)).Elements().Select(r=>Attr(r,"Id")));
                                if(Load(check,part.Key).DescendantsAndSelf().Attributes().Any(attr=>RelationshipAttribute(attr) && attr.Value.Length>0 && !ids.Contains(attr.Value)))throw new InvalidDataException("A cópia contém referência de mídia incompleta.");
                            }
                        }
                        Engine.EnsureUnchanged(a);cancel.ThrowIfCancellationRequested();result.OutputBytes=new FileInfo(tempOutput).Length;
                        if(result.OutputBytes>=result.OriginalBytes)result.Warnings.Add("A cópia foi salva com as conversões pedidas, mas o PPT completo ficou maior. O filtro de tamanho compara cada mídia; ele não descarta a cópia pronta.");
                        File.Move(tempOutput,final);tempOutput=null;result.Output=final;
                    }
                }
            }
            catch(OperationCanceledException){result.Canceled=true;result.ReplacedObjects=0;result.ReplacedPictures=0;foreach(var change in result.Changes.Where(c=>c.Status=="Substituído")){change.Status="Cancelado";change.Detail="A cópia incompleta foi descartada.";}foreach(var change in result.PictureChanges.Where(c=>c.Status=="Substituída"))change.Status="Cancelada";}
            finally
            {
                if(tempOutput!=null && File.Exists(tempOutput))try{File.Delete(tempOutput);}catch(IOException){}
                // All files in this unique staging directory were created by this operation. No recursive deletion.
                foreach(string file in Directory.GetFiles(staging))try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
                try{Directory.Delete(staging,false);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            if(result.Output==null && !result.Canceled && result.Errors.Count==0)result.Warnings.Add(options.PlaybackMode?"Nenhuma alteração segura gerou arquivos menores. As mídias foram preservadas; consulte no relatório os critérios de qualidade e os usos compartilhados.":"Nenhuma mídia passou pelo filtro de tamanho. Para converter mesmo assim, desmarque Trocar somente vídeos que gerarem arquivos menores.");
            string report=Unique(Path.Combine(Path.GetDirectoryName(a.Source),Engine.SafeName(Path.GetFileNameWithoutExtension(a.Source))+"_videos_relatorio.json"));
            Engine.SaveJsonNew(report,new { Version="2.0.1",Settings=options,Result=result });result.Report=report;
            if(progress!=null)progress(result.Canceled?0:100,result.Canceled?"Otimização cancelada":"Otimização concluída");return result;
        }
    }
}
