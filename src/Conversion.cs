using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace PptVideoSeparador
{
    public sealed class ExportOptions
    {
        public string Format { get; set; }
        public bool Subfolders { get; set; }
        public string FFmpegPath { get; set; }
        public string FFprobePath { get; set; }
        public bool ApplyPowerPointEdits { get; set; }
        public RenderSettings Render { get; set; }
        public ExportOptions() { Format="original";Render=new RenderSettings(); }
        public string Extension(string original) { return Format=="h264"?".mp4":Format=="dxv3"?".mov":original; }
        public string Description { get { return Format=="h264"?"H.264 / MP4":Format=="dxv3"?"DXV3 / MOV (Normal, sem alpha)":"Original (sem converter)"; } }
    }
    public sealed class MediaInfo
    {
        public string Codec { get; set; }
        public string CodecTag { get; set; }
        public string CodecLongName { get; set; }
        public string Container { get; set; }
        public string ContainerDescription { get; set; }
        public int DxvVersion { get; set; }
        public int BitDepth { get; set; }
        public string ColorPrimaries { get; set; }
        public string ColorTransfer { get; set; }
        public string ColorSpace { get; set; }
        public bool NeedsColorPreservation { get { return HasAlpha || BitDepth>8 || new[]{"smpte2084","arib-std-b67"}.Contains(ColorTransfer) || new[]{"bt2020","smpte431","smpte432"}.Contains(ColorPrimaries) || new[]{"bt2020nc","bt2020c","ictcp","smpte2085"}.Contains(ColorSpace); } }
        public string CodecDisplay
        {
            get
            {
                switch((Codec??"").ToLowerInvariant())
                {
                    case "h264":return "H.264";
                    case "hevc":return "H.265 / HEVC";
                    case "dxv":return DxvVersion>0?"DXV"+DxvVersion:"DXV";
                    case "prores":return "Apple ProRes";
                    case "mpeg4":return "MPEG-4 Part 2";
                    case "mpeg2video":return "MPEG-2";
                    case "mjpeg":return "Motion JPEG";
                    case "wmv3":return "WMV9";
                    case "vc1":return "VC-1";
                    case "":return "Não identificado";
                    default:return Codec.ToUpperInvariant();
                }
            }
        }
        public string PixelFormat { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string FrameRate { get; set; }
        public double Duration { get; set; }
        public int AudioTracks { get; set; }
        public string[] AudioCodecs { get; set; }
        public bool HasAlpha { get; set; }
        public double Rotation { get; set; }
        public string SampleAspectRatio { get; set; }
    }
    public sealed class VideoEdits
    {
        public double CropLeft { get; set; }
        public double CropTop { get; set; }
        public double CropRight { get; set; }
        public double CropBottom { get; set; }
        public List<string> RequiresRendering { get; set; }
        public VideoEdits(){RequiresRendering=new List<string>();}
        public bool HasCrop { get { return CropLeft!=0 || CropTop!=0 || CropRight!=0 || CropBottom!=0; } }
    }
    public static class VideoConverter
    {
        // Quote arguments using the Windows CommandLineToArgvW escaping rules; no shell is involved.
        public static string Quote(string argument)
        {
            var b=new StringBuilder("\"");int slashes=0;
            foreach(char c in argument)
            {
                if(c=='\\'){slashes++;continue;}
                if(c=='\"'){b.Append('\\',slashes*2+1);b.Append(c);slashes=0;continue;}
                b.Append('\\',slashes);slashes=0;b.Append(c);
            }
            b.Append('\\',slashes*2);return b.Append('"').ToString();
        }
        public static string Locate(string name)
        {
            string app=AppDomain.CurrentDomain.BaseDirectory;
            var candidates=new List<string> { Path.Combine(app,name),Path.Combine(app,"tools","ffmpeg",name),
                Path.GetFullPath(Path.Combine(app,"..","tools","ffmpeg",name)) };
            foreach(string folder in (Environment.GetEnvironmentVariable("PATH")??"").Split(';'))
                if(!string.IsNullOrWhiteSpace(folder))try{candidates.Add(Path.Combine(folder.Trim('"'),name));}catch(ArgumentException){}
            return candidates.FirstOrDefault(File.Exists);
        }
        public static void Prepare(ExportOptions options,CancellationToken cancel)
        {
            if(!new[]{"original","h264","dxv3"}.Contains(options.Format))throw new ArgumentException("Formato inválido. Use original, h264 ou dxv3.");
            if(options.Format=="original")return;
            options.FFmpegPath=string.IsNullOrWhiteSpace(options.FFmpegPath)?Locate("ffmpeg.exe"):Path.GetFullPath(options.FFmpegPath);
            options.FFprobePath=string.IsNullOrWhiteSpace(options.FFprobePath)?Locate("ffprobe.exe"):Path.GetFullPath(options.FFprobePath);
            if(!File.Exists(options.FFmpegPath) || !File.Exists(options.FFprobePath))
                throw new FileNotFoundException("Os componentes de conversão não foram encontrados. Mantenha ffmpeg.exe e ffprobe.exe na pasta tools\\ffmpeg ao lado do aplicativo, ou use o pacote completo.");
            string encoders=Run(options.FFmpegPath,new[]{"-hide_banner","-encoders"},cancel,null,30000);
            string encoder=options.Format=="h264"?"libx264":"dxv";
            if(!Regex.IsMatch(encoders,@"(?m)^\s*V\S*\s+"+encoder+@"\s"))
                throw new InvalidOperationException("Este conversor não inclui o codificador "+encoder+". Use o pacote completo do separador.");
        }
        internal static string Run(string program,IEnumerable<string> arguments,CancellationToken cancel,Action<string> line,int timeoutMs=0)
        {
            cancel.ThrowIfCancellationRequested();var output=new StringBuilder();var errors=new StringBuilder();
            using(var process=new Process { StartInfo=new ProcessStartInfo {
                FileName=program,Arguments=string.Join(" ",arguments.Select(Quote)),UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8 } })
            {
                process.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e)
                {if(e.Data==null)return;lock(output){if(output.Length<4*1024*1024)output.AppendLine(e.Data);}if(line!=null)line(e.Data);};
                process.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e)
                {if(e.Data==null)return;lock(errors){errors.AppendLine(e.Data);if(errors.Length>65536)errors.Remove(0,errors.Length-65536);}};
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();var watch=Stopwatch.StartNew();
                while(!process.WaitForExit(250))
                {
                    if(cancel.IsCancellationRequested || (timeoutMs>0 && watch.ElapsedMilliseconds>timeoutMs))
                    {
                        try{process.Kill();}catch(InvalidOperationException){}
                        process.WaitForExit();cancel.ThrowIfCancellationRequested();throw new TimeoutException("O conversor demorou demais para responder.");
                    }
                }
                process.WaitForExit();cancel.ThrowIfCancellationRequested();
                if(process.ExitCode!=0)
                {
                    string error=errors.ToString().Trim();if(error.Length>2500)error=error.Substring(error.Length-2500);
                    throw new InvalidOperationException("Falha na conversão/verificação (código "+process.ExitCode+"): "+error);
                }
            }
            return output.ToString();
        }
        private static Dictionary<string,object> Object(object obj) { return obj as Dictionary<string,object> ?? new Dictionary<string,object>(); }
        private static string Value(Dictionary<string,object> obj,string key)
        {object value;return obj.TryGetValue(key,out value)?Convert.ToString(value,CultureInfo.InvariantCulture):"";}
        private static double Number(string value) {double n;return double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:0;}
        private static object[] ArrayValue(Dictionary<string,object> obj,string key)
        {object v;return obj.TryGetValue(key,out v)?v as object[] ?? new object[0]:new object[0];}
        public static MediaInfo Probe(string path,ExportOptions options,CancellationToken cancel)
        {
            string raw=Run(options.FFprobePath,new[]{"-v","error","-show_streams","-show_format","-of","json",path},cancel,null,30000);
            var data=Object(new JavaScriptSerializer { MaxJsonLength=4*1024*1024 }.DeserializeObject(raw));
            var streams=ArrayValue(data,"streams").Select(Object).ToList();var video=streams.FirstOrDefault(s=>Value(s,"codec_type")=="video" && !Value(Object(s.ContainsKey("disposition")?s["disposition"]:null),"attached_pic").Equals("1"));
            if(video==null)throw new InvalidDataException("O arquivo não contém uma faixa de vídeo legível.");
            var audios=streams.Where(s=>Value(s,"codec_type")=="audio").ToArray();
            double duration=Number(Value(video,"duration"));if(duration<=0)duration=Number(Value(Object(data.ContainsKey("format")?data["format"]:null),"duration"));
            string pixel=Value(video,"pix_fmt");
            double rotation=Number(Value(Object(video.ContainsKey("tags")?video["tags"]:null),"rotate"));
            var side=ArrayValue(video,"side_data_list").Select(Object).FirstOrDefault(s=>s.ContainsKey("rotation"));if(side!=null)rotation=Number(Value(side,"rotation"));
            var format=Object(data.ContainsKey("format")?data["format"]:null);
            var info=new MediaInfo { Codec=Value(video,"codec_name"),CodecTag=Value(video,"codec_tag_string"),PixelFormat=pixel,
                BitDepth=(int)Number(Value(video,"bits_per_raw_sample")),ColorPrimaries=Value(video,"color_primaries"),ColorTransfer=Value(video,"color_transfer"),ColorSpace=Value(video,"color_space"),
                CodecLongName=Value(video,"codec_long_name"),Container=Value(format,"format_name"),ContainerDescription=Value(format,"format_long_name"),
                Rotation=rotation,SampleAspectRatio=Value(video,"sample_aspect_ratio"),
                Width=(int)Number(Value(video,"width")),Height=(int)Number(Value(video,"height")),FrameRate=Value(video,"avg_frame_rate"),Duration=duration,
                AudioTracks=audios.Length,AudioCodecs=audios.Select(s=>Value(s,"codec_name")).ToArray(),
                HasAlpha=pixel.Contains("yuva") || pixel.Contains("gbrap") || new[]{"rgba","bgra","argb","abgr","pal8","ya8","ya16le","ya16be"}.Contains(pixel) };
            if(info.BitDepth==0){var depth=Regex.Match(pixel,@"(10|12|14|16)(?:le|be)$");info.BitDepth=depth.Success?int.Parse(depth.Groups[1].Value):8;}
            if(info.Codec=="dxv")
            {
                try{info.DxvVersion=ReadDxvVersion(path,options,cancel);}
                catch(OperationCanceledException){throw;}
                catch(Exception){info.DxvVersion=0;}
            }
            return info;
        }
        private static int ReadDxvVersion(string path,ExportOptions options,CancellationToken cancel)
        {
            string json=Run(options.FFprobePath,new[]{"-v","error","-select_streams","v:0","-read_intervals","%+#1","-show_packets","-show_entries","packet=pos,size","-of","json",path},cancel,null,30000);
            var packet=ArrayValue(Object(new JavaScriptSerializer().DeserializeObject(json)),"packets").FirstOrDefault();
            long position;if(packet==null || !long.TryParse(Value(Object(packet),"pos"),out position) || position<0)return 0;
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read))
            {
                if(position>file.Length-12)return 0;file.Position=position;var bytes=new byte[12];if(file.Read(bytes,0,12)!=12)return 0;
                uint signature=BitConverter.ToUInt32(bytes,0);
                // Modern DXV frame headers, as read by FFmpeg's DXV decoder.
                // https://ffmpeg.org/doxygen/trunk/dxv_8c_source.html
                if(new uint[]{0x44585431u,0x44585435u,0x59434736u,0x59473130u}.Contains(signature))
                {int version=bytes[4]-1;return version>=1 && version<=3?version:0;}
                return 0;
            }
        }
        public static MediaInfo ConvertFile(string input,string output,ExportOptions options,CancellationToken cancel,Action<int,string> progress,List<string> warnings,VideoItem clip=null)
        {
            var source=Probe(input,options,cancel);
            int width=source.Width,height=source.Height;double duration=source.Duration,start=0,end=0;
            var filters=new List<string>();
            if(options.ApplyPowerPointEdits && clip!=null)
            {
                var edits=clip.Edits ?? new VideoEdits();
                if(edits.RequiresRendering.Count>0)throw new InvalidOperationException("Este vídeo tem edições que exigem renderização pelo PowerPoint: "+string.Join(", ",edits.RequiresRendering)+". Para obter apenas o vídeo de origem, desative Aplicar cortes e recorte do PPT.");
                start=Number(clip.TrimStartMs)/1000.0;end=Number(clip.TrimEndMs)/1000.0;
                if(start<0 || end<0 || ((start>0 || end>0) && (duration<=0 || start+end>=duration)))throw new InvalidDataException("Os cortes do PowerPoint não correspondem à duração do vídeo incorporado. Confira os cortes no PPT antes de exportar.");
                duration-=start+end;
                if(edits.HasCrop)
                {
                    if(edits.CropLeft<0 || edits.CropTop<0 || edits.CropRight<0 || edits.CropBottom<0 || edits.CropLeft+edits.CropRight>=1 || edits.CropTop+edits.CropBottom>=1)
                        throw new InvalidDataException("Este recorte tem margens fora da imagem ou remove toda a imagem. Use a renderização do PowerPoint para preservar esse enquadramento.");
                    int left=(int)Math.Round(source.Width*edits.CropLeft),top=(int)Math.Round(source.Height*edits.CropTop);
                    int right=(int)Math.Round(source.Width*(1-edits.CropRight)),bottom=(int)Math.Round(source.Height*(1-edits.CropBottom));
                    width=right-left;height=bottom-top;
                    if(width<=0 || height<=0)throw new InvalidDataException("O recorte do vídeo não possui área útil.");
                    filters.Add("format=rgba");filters.Add("crop="+width+":"+height+":"+left+":"+top+":exact=1");
                }
            }
            else if(clip!=null && (Number(clip.TrimStartMs)>0 || Number(clip.TrimEndMs)>0 || (clip.Edits!=null && (clip.Edits.HasCrop || clip.Edits.RequiresRendering.Count>0))))
                warnings.Add("As edições do PowerPoint não foram aplicadas; foi convertido o vídeo original completo.");
            if(source.HasAlpha)warnings.Add("A origem pode conter transparência; o perfil escolhido não preserva alpha.");
            if(options.Format=="h264" && (width%2!=0 || height%2!=0))warnings.Add("H.264: foi acrescentada uma borda de até 1 pixel para obter dimensões pares.");
            var args=new List<string> {"-hide_banner","-nostdin","-loglevel","error","-n","-i",input,"-map","0:v:0","-map","0:a?","-map_metadata","0","-sn","-dn","-fps_mode","passthrough"};
            if(start>0)args.AddRange(new[]{"-ss",start.ToString("0.#########",CultureInfo.InvariantCulture)});
            if(start>0 || end>0)args.AddRange(new[]{"-t",duration.ToString("0.#########",CultureInfo.InvariantCulture)});
            if(options.Format=="h264")
            {
                filters.Add("pad=ceil(iw/2)*2:ceil(ih/2)*2");
                args.AddRange(new[]{"-c:v","libx264","-preset","medium","-crf","18","-pix_fmt","yuv420p","-c:a","aac","-b:a","192k","-movflags","+faststart","-f","mp4"});
                width+=width%2;height+=height%2;
            }
            else args.AddRange(new[]{"-c:v","dxv","-format","dxt1","-pix_fmt","rgba","-tag:v","DXD3","-c:a","pcm_s16le","-f","mov"});
            if(filters.Count>0)args.AddRange(new[]{"-vf",string.Join(",",filters)});
            args.AddRange(new[]{"-progress","pipe:1","-nostats",output});
            Run(options.FFmpegPath,args,cancel,delegate(string text)
            {
                if(!text.StartsWith("out_time_us=",StringComparison.Ordinal) || duration<=0)return;
                double seconds=Number(text.Substring(12))/1000000.0;
                if(progress!=null)progress((int)Math.Min(99,seconds/duration*100),"Convertendo");
            });
            if(progress!=null)progress(99,"Verificando codec e duração");
            var actual=Probe(output,options,cancel);string expected=options.Format=="h264"?"h264":"dxv";
            if(actual.Codec!=expected)throw new InvalidDataException("O resultado não está no codec solicitado: "+actual.Codec);
            if(actual.Width!=width || actual.Height!=height)throw new InvalidDataException("A resolução gerada diverge da resolução esperada.");
            if(actual.AudioTracks!=source.AudioTracks)throw new InvalidDataException("O número de faixas de áudio mudou durante a conversão.");
            string audio=options.Format=="h264"?"aac":"pcm_s16le";
            if(actual.AudioCodecs.Any(c=>c!=audio))throw new InvalidDataException("O codec de áudio gerado não é o esperado.");
            if(duration>0 && Math.Abs(actual.Duration-duration)>Math.Max(0.25,duration*0.01))throw new InvalidDataException("A duração gerada diverge da duração esperada. O arquivo não será publicado como concluído.");
            if(options.Format=="dxv3")VerifyDxv3(output,options,cancel);
            return actual;
        }
        private static void VerifyDxv3(string path,ExportOptions options,CancellationToken cancel)
        {
            string json=Run(options.FFprobePath,new[]{"-v","error","-select_streams","v:0","-read_intervals","%+#1","-show_packets","-show_entries","packet=pos,size","-of","json",path},cancel,null,30000);
            var packets=ArrayValue(Object(new JavaScriptSerializer().DeserializeObject(json)),"packets");
            if(packets.Length==0)throw new InvalidDataException("O DXV não contém quadros.");
            var first=Object(packets[0]);long pos;
            if(!long.TryParse(Value(first,"pos"),out pos) || pos<0)throw new InvalidDataException("Não foi possível verificar a versão do DXV.");
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read))
            {
                file.Position=pos;var header=new byte[12];
                if(file.Read(header,0,12)!=12 || BitConverter.ToUInt32(header,0)!=1146639409u || header[4]!=4)
                    throw new InvalidDataException("O resultado não tem o cabeçalho de DXV3 Normal esperado.");
            }
        }
    }
    public static class MediaDescription
    {
        public static string Codec(VideoItem video)
        {return video.OriginalMedia!=null?video.OriginalMedia.CodecDisplay:!video.Embedded?"Não verificado":!string.IsNullOrEmpty(video.QualityProbeError)?"Não identificado":"Não medido";}
        public static string Extension(VideoItem video)
        {return string.IsNullOrWhiteSpace(video.Extension)?"Não identificada":video.Extension.ToLowerInvariant();}
        public static string Describe(VideoItem video)
        {
            string text="Codec de vídeo: "+Codec(video)+" | Extensão no PPT: "+Extension(video)+".";
            var media=video.OriginalMedia;
            if(media==null)return text+Environment.NewLine+(!video.Embedded?"Vídeo vinculado/online: o codec não foi verificado.":video.QualityProbeError??"O codec ainda não foi medido.");
            text+=Environment.NewLine+"Codec detectado: "+media.Codec+(string.IsNullOrEmpty(media.CodecLongName)?"":" — "+media.CodecLongName)+". Tag: "+media.CodecTag+".";
            if(!string.IsNullOrEmpty(media.Container))text+=Environment.NewLine+"Contêiner detectado: "+media.ContainerDescription+" ("+media.Container+").";
            if(media.Codec=="dxv" && media.DxvVersion==0)text+=Environment.NewLine+"DXV detectado; a versão não foi confirmada pelo cabeçalho.";
            return text;
        }
    }
}
