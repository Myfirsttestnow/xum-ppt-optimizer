using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace PptVideoSeparador
{
    public static class QualityAdvisor
    {
        public static double Rate(string text)
        {
            double n,d;var parts=(text??"").Split('/');
            if(parts.Length==2 && double.TryParse(parts[0],NumberStyles.Float,CultureInfo.InvariantCulture,out n) && double.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out d))return d>0?n/d:0;
            return double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:0;
        }
        public static void Inspect(Analysis analysis,Action<int,string> progress=null,CancellationToken cancel=default(CancellationToken),IEnumerable<VideoItem> videos=null)
        {
            Engine.EnsureUnchanged(analysis);
            var selected=(videos??analysis.Videos).Where(v=>v.Available && v.Embedded).GroupBy(v=>v.MediaPart).ToList();
            var probe=VideoConverter.Locate("ffprobe.exe");
            if(probe==null){foreach(var v in selected.SelectMany(g=>g))v.QualityProbeError="Conversor ausente: não foi possível medir a resolução original.";return;}
            string staging=Path.Combine(Path.GetTempPath(),"PptAdvice-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
            try
            {
                using(var file=new FileStream(analysis.Source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
                for(int i=0;i<selected.Count;i++)
                {
                    cancel.ThrowIfCancellationRequested();var group=selected[i];
                    var known=analysis.Videos.Where(v=>v.MediaPart==group.Key).Select(v=>v.OriginalMedia).FirstOrDefault(m=>m!=null);
                    string temp=Path.Combine(staging,Guid.NewGuid().ToString("N")+group.First().Extension);
                    try
                    {
                        if(known==null)
                        {
                            using(var input=zip.GetEntry(group.Key).Open())using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
                            {var buffer=new byte[1024*1024];int count;while((count=input.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();output.Write(buffer,0,count);}}
                            known=VideoConverter.Probe(temp,new ExportOptions { FFprobePath=probe },cancel);
                        }
                        foreach(var v in analysis.Videos.Where(v=>v.MediaPart==group.Key)){v.OriginalMedia=known;v.QualityProbeError=null;}
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception ex){foreach(var v in group)v.QualityProbeError="Não foi possível ler a resolução/FPS: "+ex.Message;}
                    finally{if(File.Exists(temp))File.Delete(temp);}
                    if(progress!=null)progress((i+1)*100/Math.Max(1,selected.Count),"Medindo vídeos para recomendar resolução ("+(i+1)+"/"+selected.Count+")");
                }
                Engine.EnsureUnchanged(analysis);
            }
            finally{foreach(string f in Directory.GetFiles(staging))try{File.Delete(f);}catch(IOException){}try{Directory.Delete(staging,false);}catch(IOException){}}
        }
        public static ResolutionAdvice Calculate(Analysis analysis,VideoItem video,int outputWidth=1920,int outputHeight=1080,bool forPlayback=false)
        {
            if(outputWidth<320 || outputHeight<180 || outputWidth>32768 || outputHeight>32768)throw new ArgumentException("Resolução de saída inválida.");
            var media=video.OriginalMedia;if(media==null || media.Width<=0 || media.Height<=0)return null;
            double scale=Math.Min(outputWidth/Math.Max(1,analysis.SlideWidth),outputHeight/Math.Max(1,analysis.SlideHeight));
            double dw=video.Bounds==null?0:video.Bounds.W*scale,dh=video.Bounds==null?0:video.Bounds.H*scale;
            if(video.FullScreen){dw=outputWidth;dh=outputHeight;}
            double fps=Rate(media.FrameRate);var notes=new List<string>();
            bool keep=(video.FullScreen && !forPlayback) || video.MayChangeSize || video.ComplexGeometry || dw<=0 || dh<=0;
            double cropX=1-(video.Edits==null?0:video.Edits.CropLeft+video.Edits.CropRight),cropY=1-(video.Edits==null?0:video.Edits.CropTop+video.Edits.CropBottom);
            if(cropX<=0 || cropY<=0 || cropX>1 || cropY>1){keep=true;cropX=cropY=1;notes.Add("Recorte complexo: conservar dimensões originais e conferir no PowerPoint.");}
            // The saved slide rectangle defines the displayed proportions, including non-square source pixels.
            if(Math.Abs(media.Rotation)>0.01)
            {keep=true;notes.Add("Orientação de câmera especial: conferir a reprodução.");}
            bool rotated=Math.Abs(Math.Abs(media.Rotation)%180-90)<0.01;
            int sw=rotated?media.Height:media.Width,sh=rotated?media.Width:media.Height;
            double needed=Math.Max(dw/(sw*cropX),dh/(sh*cropY));
            bool tooSmall=dw>0 && dh>0 && needed>1.02;
            double margin=forPlayback && (video.FullScreen || video.Coverage>=.95)?1:1.10;
            double ratio=keep?1:Math.Min(1,needed*margin);
            double targetHeight=sh*ratio;
            int tier=new[]{144,240,360,480,720,1080,1440,2160,4320}.FirstOrDefault(h=>h>=targetHeight);
            if(tier==0)tier=sh;
            ratio=keep?1:Math.Min(1,tier/(double)sh);
            int width=Math.Max(2,(int)Math.Floor(sw*ratio/2)*2),height=Math.Max(2,(int)Math.Floor(sh*ratio/2)*2);
            if(tooSmall)notes.Add("A origem já tem menos pixels que a área de exibição. Converter não recupera detalhes.");
            if(video.MayChangeSize)notes.Add("Há animação que pode ampliar/mover o vídeo; conservar a resolução original.");
            if(fps<=0)notes.Add("FPS não identificado; confira antes de reduzir a taxa de quadros.");
            if(fps>60)notes.Add("A origem supera 60 FPS; este conversor limita a saída a 60 FPS.");
            if(media.HasAlpha)notes.Add("A origem pode ter transparência; o perfil MP4 do aplicativo não a preserva.");
            string rate=fps>0?Math.Min(60,fps).ToString("0.###",CultureInfo.CurrentCulture):"?";
            return new ResolutionAdvice {
                OutputWidth=outputWidth,OutputHeight=outputHeight,DisplayWidth=(int)Math.Ceiling(dw),DisplayHeight=(int)Math.Ceiling(dh),Width=width,Height=height,FrameRate=fps>0?Math.Min(60,fps):30,SourceTooSmall=tooSmall,KeepOriginalSize=keep,
                Summary=width+" × "+height+" | "+rate+" FPS"+(tooSmall?" ⚠":""),
                Reason="Origem: "+media.Width+" × "+media.Height+". No slide: cerca de "+(int)Math.Ceiling(dw)+" × "+(int)Math.Ceiling(dh)+" px para saída "+outputWidth+" × "+outputHeight+". "+(keep?"Conservar dimensões originais.":"Sugestão com margem de 10% e proporção original; considera o recorte do PPT.")+" Preferência: MP4/H.264. GIF pode alterar cores e aumentar o arquivo.",
                Warning=string.Join(" ",notes)
            };
        }
        public static void Recalculate(Analysis analysis,int width,int height)
        {foreach(var video in analysis.Videos)video.QualityAdvice=Calculate(analysis,video,width,height);}
        public static string Describe(VideoItem video)
        {return video.QualityAdvice==null?(video.QualityProbeError??"Resolução/FPS ainda não medidos."):"Recomendação: "+video.QualityAdvice.Summary+Environment.NewLine+video.QualityAdvice.Reason+(string.IsNullOrEmpty(video.QualityAdvice.Warning)?"":Environment.NewLine+video.QualityAdvice.Warning);}
    }
}
