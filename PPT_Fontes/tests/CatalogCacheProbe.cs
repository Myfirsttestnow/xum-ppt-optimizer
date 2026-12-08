using System;
using System.IO;
using System.Threading;
using PptFontes;
public class CatalogCacheProbe
{
    public static int Main(string[] args)
    {
        var c = new Catalog(new FontHttp(), args[0]);
        foreach (string provider in new[] { "google-tree.json", "fontsource-list.json", "fontshare-list.json" })
        {
            try
            {
                string text = File.ReadAllText(Path.Combine(args[0], provider));
                if (provider.StartsWith("google")) c.ParseGoogle(text);
                else if (provider.StartsWith("fontsource")) c.ParseFontsource(text);
                else c.ParseFontshare(text);
                Console.WriteLine(provider + " OK google=" + c.GooglePaths.Count + " fontsource=" + c.FontsourceFamilies.Count + " fontshare=" + c.FontshareFamilies.Count);
            }
            catch (Exception ex) { Console.WriteLine(provider + " ERROR " + ex.GetType().Name + ": " + ex.Message); }
        }
        return 0;
    }
}
