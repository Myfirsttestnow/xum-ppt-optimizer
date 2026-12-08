using System;
using System.Globalization;
using System.IO;

namespace PptVideoSeparador
{
    public sealed class ClipWindow
    {
        public double SourceSeconds { get; set; }
        public double StartSeconds { get; set; }
        public double EndSeconds { get; set; }
        public double UsedSeconds { get; set; }
        public bool Applied { get; set; }
        private static double Milliseconds(string text)
        {double value;if(string.IsNullOrEmpty(text))return 0;if(!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value) || double.IsNaN(value) || double.IsInfinity(value) || value<0)throw new InvalidDataException("Corte de tempo inválido no PPT.");return value;}
        public static ClipWindow From(VideoItem video,double duration,bool apply=true)
        {
            if(duration<=0 || double.IsInfinity(duration) || double.IsNaN(duration))throw new InvalidDataException("Não foi possível medir a duração da mídia original.");
            double start=apply?Milliseconds(video.TrimStartMs)/1000:0,endRemoved=apply?Milliseconds(video.TrimEndMs)/1000:0;
            if(start+endRemoved>=duration)throw new InvalidDataException("Os cortes salvos no PPT removem toda a mídia. Confira o início e o fim no PowerPoint.");
            return new ClipWindow { SourceSeconds=duration,StartSeconds=start,EndSeconds=duration-endRemoved,UsedSeconds=duration-start-endRemoved,Applied=start>0 || endRemoved>0 };
        }
        public static string Time(double seconds)
        {
            var value=TimeSpan.FromSeconds(Math.Max(0,seconds));
            string time=seconds>=3600?((int)value.TotalHours).ToString("D2")+":"+value.Minutes.ToString("D2")+":"+value.Seconds.ToString("D2"):((int)value.TotalMinutes).ToString("D2")+":"+value.Seconds.ToString("D2");
            return time+(value.Milliseconds==0?"":"."+value.Milliseconds.ToString("D3").TrimEnd('0'));
        }
        public static string Summary(VideoItem video)
        {
            if(video.OriginalMedia==null)return "Não medido";
            try{var span=From(video,video.OriginalMedia.Duration);return Time(span.SourceSeconds)+" → "+Time(span.UsedSeconds)+(video.Loop?" ↻":"");}
            catch(InvalidDataException){return "Conferir cortes";}
        }
        public static string Describe(VideoItem video)
        {
            if(video.OriginalMedia==null)return "Duração original ainda não medida.";
            try{var span=From(video,video.OriginalMedia.Duration);return "Original: "+Time(span.SourceSeconds)+" | Trecho usado: "+Time(span.UsedSeconds)+" ("+Time(span.StartSeconds)+" até "+Time(span.EndSeconds)+"). "+(span.Applied?"Otimizar só o trecho remove o restante da mídia na cópia.":"Sem cortes de tempo salvos: será usado o vídeo completo.")+(video.Loop?" Loop ativado no PPT.":"");}
            catch(InvalidDataException ex){return ex.Message;}
        }
    }
}
