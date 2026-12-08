using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PptFontes
{
    public sealed class FontUse
    {
        public string Name { get; set; }
        public List<int> Slides { get; set; }
        public List<string> Locations { get; set; }
        public List<string> Styles { get; set; }
        public bool UsedInText { get; set; }
        public bool Embedded { get; set; }
        public bool Installed { get; set; }
        public string MatchedFamily { get; set; }
        public string MatchNote { get; set; }
        public string GoogleId { get; set; }
        public string FontsourceId { get; set; }
        public string FontshareId { get; set; }
        public string AdobeSearchUrl { get { return AdobeLinks.Resolve(Name).Url; } }
        public string AdobeStatus { get { return AdobeLinks.Resolve(Name).Description; } }
        public string AdobeLinkLabel { get { return AdobeLinks.Resolve(Name).Label; } }
        public string MicrosoftDownloadUrl { get { return MicrosoftFonts.DownloadPage(Name); } }
        public string MicrosoftStatus { get { return MicrosoftFonts.Description(Name); } }
        public string MicrosoftLinkLabel { get { return MicrosoftDownloadUrl == null ? "—" : "Baixar"; } }
        public string Status { get; set; }
        public string Detail { get; set; }
        public List<string> DownloadedFiles { get; set; }
        public FontUse()
        {
            Slides = new List<int>(); Locations = new List<string>(); Styles = new List<string>();
            DownloadedFiles = new List<string>(); Status = "Aguardando busca"; Detail = "";
        }
        public bool Found { get { return GoogleId != null || FontsourceId != null || FontshareId != null; } }
        public string Source { get { return string.Join(" + ", new[] { GoogleId != null ? "Google Fonts" : null, FontsourceId != null ? "Fontsource" : null, FontshareId != null ? "Fontshare" : null, MicrosoftDownloadUrl != null ? "Microsoft (site oficial)" : null }.Where(x => x != null)); } }
        public string Usage { get { return UsedInText ? "Texto" : Embedded ? "Incorporada" : "Declarada / tema"; } }
    }
    public sealed class FontReport
    {
        public string Presentation { get; set; }
        public string AnalyzedAt { get; set; }
        public long SourceBytes { get; set; }
        public long SourceModifiedTicks { get; set; }
        public int SlideCount { get; set; }
        public List<FontUse> Fonts { get; set; }
        public List<string> Warnings { get; set; }
        public FontReport() { Fonts = new List<FontUse>(); Warnings = new List<string>(); AnalyzedAt = DateTime.Now.ToString("s"); }
    }
    public sealed class FontAsset
    {
        public string Name { get; set; }
        public string Url { get; set; }
        public string Subset { get; set; }
        public bool IsLicense { get; set; }
        public byte[] Content { get; set; }
        public string ArchiveEntry { get; set; }
    }
    public static class Names
    {
        public static string Key(string name)
        {
            if (name == null) return "";
            return new string(name.Trim().TrimStart('@').Normalize(NormalizationForm.FormC).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        }
        public static IEnumerable<string> FamilyCandidates(string name)
        {
            yield return name.Trim().TrimStart('@');
            // Only remove a suffix after an exact family lookup has failed. No fuzzy substitution.
            var family = Regex.Replace(name, @"(?:[\s-]+(?:extra[\s-]?light|ultra[\s-]?light|semi[\s-]?bold|demi[\s-]?bold|extra[\s-]?bold|ultra[\s-]?bold|regular|normal|medium|bold|italic|oblique|light|thin|black|heavy))+$", "", RegexOptions.IgnoreCase).Trim();
            if (family.Length > 0 && Key(family) != Key(name)) yield return family;
        }
        public static string FileName(string name)
        {
            var result = new string((name ?? "fonte").Select(c => Path.GetInvalidFileNameChars().Contains(c) || c < 32 ? '_' : c).ToArray()).Trim().TrimEnd('.');
            return result.Length == 0 ? "fonte" : result.Length > 100 ? result.Substring(0, 100) : result;
        }
    }
    public static class Reports
    {
        public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024, RecursionLimit = 100 }; }
        public static void SaveJson(string path, object value) { File.WriteAllText(path, Json().Serialize(value), new UTF8Encoding(false)); }
        public static void Save(FontReport report, string folder)
        {
            Directory.CreateDirectory(folder);
            SaveJson(Path.Combine(folder, "relatorio-fontes.json"), report);
            var csv = new StringBuilder("Fonte;Uso;Slides;Estilos;Instalada;Incorporada;Origem;Familia encontrada;Situacao;Detalhes;Adobe Fonts;Consulta Adobe;Microsoft;Download Microsoft\r\n");
            foreach (var f in report.Fonts)
                csv.AppendLine(string.Join(";", new[] { f.Name, f.Usage, string.Join(", ", f.Slides), string.Join(", ", f.Styles), f.Installed ? "Sim" : "Nao", f.Embedded ? "Sim" : "Nao", f.Source, f.MatchedFamily, f.Status, f.MatchNote + " " + f.Detail, f.AdobeSearchUrl, f.AdobeStatus, f.MicrosoftDownloadUrl, f.MicrosoftDownloadUrl == null ? "" : f.MicrosoftStatus }.Select(Quote)));
            File.WriteAllText(Path.Combine(folder, "relatorio-fontes.csv"), csv.ToString(), new UTF8Encoding(true));
            var summary = new StringBuilder("PPT FONTES 1.4\r\n" + report.Presentation + "\r\n\r\n");
            foreach (var f in report.Fonts)
                summary.AppendLine(f.Name + " | " + f.Usage + " | slides " + string.Join(", ", f.Slides) + " | " + f.Status + " | " + f.Source + "\r\n" + f.MatchNote + " " + f.Detail + "\r\nAdobe (" + f.AdobeStatus + "): " + f.AdobeSearchUrl + "\r\n" + (f.MicrosoftDownloadUrl == null ? "" : "Microsoft: " + f.MicrosoftDownloadUrl + "\r\n" + f.MicrosoftStatus + "\r\n"));
            summary.AppendLine("AVISOS\r\n" + string.Join("\r\n", report.Warnings));
            File.WriteAllText(Path.Combine(folder, "LEIA-RELATORIO.txt"), summary.ToString(), new UTF8Encoding(true));
        }
        static string Quote(string value)
        {
            value = value ?? "";
            // Avoid spreadsheet formula interpretation for font names from an untrusted deck.
            if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
