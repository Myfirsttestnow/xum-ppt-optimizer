using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PptFontes
{
    public sealed class AdobeLink
    {
        public string Url { get; set; }
        public string Label { get; set; }
        public string Description { get; set; }
    }
    public static class AdobeLinks
    {
        // These family pages and face names were checked on Adobe Fonts.
        static readonly Dictionary<string, string> GothamStyles = BuildGotham();
        static readonly string[] HelveticaFaces = {
            "Helvetica Neue LT Pro 25 Ultra Light", "Helvetica Neue LT Pro 26 Ultra Light Italic",
            "Helvetica Neue LT Pro 35 Thin", "Helvetica Neue LT Pro 36 Thin Italic",
            "Helvetica Neue LT Pro 45 Light", "Helvetica Neue LT Pro 46 Light Italic",
            "Helvetica Neue LT Pro 55 Roman", "Helvetica Neue LT Pro 56 Italic",
            "Helvetica Neue LT Pro 65 Medium", "Helvetica Neue LT Pro 66 Medium Italic",
            "Helvetica Neue LT Pro 75 Bold", "Helvetica Neue LT Pro 76 Bold Italic",
            "Helvetica Neue LT Pro 77 Bold Condensed", "Helvetica Neue LT Pro 97 Black Condensed"
        };
        static Dictionary<string, string> BuildGotham()
        {
            var result = new Dictionary<string, string>();
            foreach (var width in new[] { "", "XNarrow ", "Narrow ", "Condensed " })
            {
                var weights = width == "XNarrow " ? new[] { "Thin", "Light", "Book", "Medium", "Bold", "Black", "Ultra" }
                    : width == "Condensed " ? new[] { "Thin", "Extra Light", "Light", "Book", "Medium", "Bold", "Black", "Extra Black", "Ultra" }
                    : new[] { "Thin", "Extra Light", "Light", "Book", "Medium", "Bold", "Black", "Ultra" };
                foreach (string weight in weights)
                    foreach (string italic in new[] { "", " Italic" })
                    {
                        string face = "Gotham " + width + weight + italic; result[Names.Key(face)] = face;
                    }
            }
            return result;
        }
        static AdobeLink Family(string slug, string family, string face)
        {
            return new AdobeLink {
                Url = "https://fonts.adobe.com/fonts/" + slug + (face == null ? "" : "#:~:text=" + Uri.EscapeDataString(face)),
                Label = face == null ? "Ver família" : "Ver estilo",
                Description = "Página da família " + family + " conferida no Adobe Fonts." + (face == null ? " Confira a variante desejada na página." : " Estilo localizado: " + face + ".") + " A ativação continua manual com sua conta."
            };
        }
        public static AdobeLink Resolve(string name)
        {
            name = name ?? ""; string key = Names.Key(name), face;
            if (GothamStyles.TryGetValue(key, out face)) return Family("gotham", "Gotham", face);
            if (key == "gotham") return Family("gotham", "Gotham", null);
            if (key.StartsWith("helveticaneue") && !key.StartsWith("helveticaneueworld"))
            {
                string exact = HelveticaFaces.FirstOrDefault(x => Names.Key(x) == key);
                var link = Family("helvetica-neue", "Helvetica Neue", exact);
                if (exact == null && key != "helveticaneue")
                    link.Description = "Família Helvetica Neue localizada na Adobe como LT Pro. O nome do PPT ('" + name + "') não foi confirmado como a mesma edição/variante. A página não comprova equivalência com LT Std ou Thin Cn; confira antes de ativar. Nenhuma fonte foi substituída no PPT.";
                return link;
            }
            string query = Names.FamilyCandidates(name).LastOrDefault() ?? name;
            return new AdobeLink {
                Url = "https://fonts.adobe.com/search?query=" + Uri.EscapeDataString(query), Label = "Buscar",
                Description = "Consulta manual / ativação pelo Creative Cloud. Não há página ou estilo exato confirmado para este nome; a busca usa a família '" + query + "'."
            };
        }
    }
}
