using System;
using System.Collections.Generic;
using System.Linq;

namespace PptVideoSeparador
{
    public sealed class ReplacementSelection
    {
        public string Label { get; private set; }
        public List<VideoItem> Videos { get; private set; }
        public override string ToString(){return Label;}
        private ReplacementSelection(string label,IEnumerable<VideoItem> videos)
        {Videos=videos.Distinct().OrderBy(v=>v.Slide).ThenBy(v=>v.VideoNumber).ToList();Label=label+" ("+Videos.Count+" vídeos)";}
        public static List<ReplacementSelection> Choices(Analysis analysis,IEnumerable<VideoItem> highlighted,int currentSlide)
        {
            var all=analysis.Videos.Where(v=>v.Embedded && v.Available).ToList();
            var rows=highlighted.Where(v=>all.Contains(v)).Distinct().ToList();
            var choices=new List<ReplacementSelection>();
            if(rows.Count>1)choices.Add(new ReplacementSelection("Linhas selecionadas na tabela",rows));
            if(currentSlide>0 && all.Any(v=>v.Slide==currentSlide))choices.Add(new ReplacementSelection("Todos os vídeos do slide "+currentSlide.ToString("D3"),all.Where(v=>v.Slide==currentSlide)));
            if(rows.Count==1)choices.Add(new ReplacementSelection("Somente a linha selecionada",rows));
            if(all.Any(v=>v.Selected))choices.Add(new ReplacementSelection("Todos os vídeos marcados na coluna Usar",all.Where(v=>v.Selected)));
            if(all.Any(v=>v.Selected && v.Category=="Fundo"))choices.Add(new ReplacementSelection("Somente os fundos marcados",all.Where(v=>v.Selected && v.Category=="Fundo")));
            return choices;
        }
    }
}
