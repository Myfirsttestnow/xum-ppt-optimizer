using System;
using System.Collections.Generic;

namespace PptFontes
{
    public static class MicrosoftFonts
    {
        public const string AptosDownloadPage = "https://www.microsoft.com/en-us/download/details.aspx?id=106087";
        static readonly HashSet<string> AptosNames = BuildAptosNames();
        static HashSet<string> BuildAptosNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string weight in new[] { "", "Light", "SemiBold", "Bold", "ExtraBold", "Black" })
                foreach (string italic in new[] { "", "Italic" })
                    names.Add(Names.Key("Aptos " + weight + " " + italic));
            foreach (string family in new[] { "Display", "Mono", "Narrow", "Serif" })
                foreach (string weight in new[] { "", "Bold" })
                    foreach (string italic in new[] { "", "Italic" })
                        names.Add(Names.Key("Aptos " + family + " " + weight + " " + italic));
            foreach (string family in new[] { "Aptos", "Aptos Display", "Aptos Mono", "Aptos Narrow", "Aptos Serif" })
                names.Add(Names.Key(family + " Regular"));
            return names;
        }
        public static string DownloadPage(string fontName)
        {
            return AptosNames.Contains(Names.Key(fontName)) ? AptosDownloadPage : null;
        }
        public static string Description(string fontName)
        {
            return DownloadPage(fontName) == null ? "Não há um pacote oficial da Microsoft cadastrado para esta fonte."
                : "Pacote oficial Microsoft Aptos Fonts para instalação local, incluindo Aptos Display. Use Baixar na Microsoft, faça o download do ZIP no site e instale as fontes pelo Windows. Depois clique em Verificar instaladas e reabra o PowerPoint. Este download é independente da ativação pelo Adobe Fonts.";
        }
    }
}
