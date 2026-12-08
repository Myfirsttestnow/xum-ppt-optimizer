using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
using PptFontes;

public class FontTests
{
    static int assertions;
    const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    const string P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static void Check(bool value, string message) { assertions++; if (!value) throw new Exception(message); }
    static void Throws<T>(Action action, string message) where T : Exception
    { assertions++; try { action(); } catch (T) { return; } throw new Exception(message); }
    class FakeHttp : IFontHttp
    {
        public Dictionary<string, byte[]> Data = new Dictionary<string, byte[]>();
        public byte[] Get(string url, CancellationToken token)
        { token.ThrowIfCancellationRequested(); byte[] value; if (!Data.TryGetValue(url, out value)) throw new IOException("Simulated offline / missing URL: " + url); return value; }
        public void Text(string url, string text) { Data[url] = Encoding.UTF8.GetBytes(text); }
    }
    static string Rel(params string[] rows)
    {
        return "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>" + string.Join("", rows) + "</Relationships>";
    }
    static string Link(string id, string kind, string target) { return "<Relationship Id='" + id + "' Type='" + R + "/" + kind + "' Target='" + target + "'/>"; }
    static string Shape(string text, string props, string type)
    {
        return "<p:sp><p:nvSpPr><p:cNvPr id='2' name='Text'/><p:cNvSpPr/><p:nvPr>" + (type == null ? "" : "<p:ph type='" + type + "' idx='0'/>") + "</p:nvPr></p:nvSpPr><p:spPr/><p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:r>" + props + "<a:t>" + text + "</a:t></a:r></a:p></p:txBody></p:sp>";
    }
    static string Slide(string shapes) { return "<p:sld xmlns:p='" + P + "' xmlns:a='" + A + "' xmlns:r='" + R + "'><p:cSld><p:spTree>" + shapes + "</p:spTree></p:cSld></p:sld>"; }
    static string Theme(string title, string body)
    {
        return "<a:theme xmlns:a='" + A + "' name='Test'><a:themeElements><a:fontScheme name='Test'><a:majorFont><a:latin typeface='" + title + "'/><a:ea typeface=''/><a:cs typeface=''/><a:font script='Jpan' typeface='Noto Sans JP'/></a:majorFont><a:minorFont><a:latin typeface='" + body + "'/><a:ea typeface=''/><a:cs typeface=''/><a:font script='Jpan' typeface='Noto Serif JP'/><a:font script='Arab' typeface='Noto Naskh Arabic'/><a:font script='Hans' typeface='Unused Chinese Theme'/></a:minorFont></a:fontScheme></a:themeElements></a:theme>";
    }
    static string Master()
    {
        return "<p:sldMaster xmlns:p='" + P + "' xmlns:a='" + A + "'><p:cSld><p:spTree/></p:cSld><p:txStyles><p:titleStyle><a:lvl1pPr><a:defRPr><a:latin typeface='+mj-lt'/></a:defRPr></a:lvl1pPr></p:titleStyle><p:bodyStyle><a:lvl1pPr><a:defRPr><a:latin typeface='+mn-lt'/><a:ea typeface='+mn-ea'/><a:cs typeface='+mn-cs'/></a:defRPr></a:lvl1pPr></p:bodyStyle><p:otherStyle><a:defPPr><a:defRPr><a:latin typeface='+mn-lt'/></a:defRPr></a:defPPr></p:otherStyle></p:txStyles></p:sldMaster>";
    }
    static void Fixture(string file, bool strict)
    {
        var parts = new Dictionary<string, string>();
        parts["ppt/presentation.xml"] = "<p:presentation xmlns:p='" + P + "' xmlns:a='" + A + "' xmlns:r='" + R + "'><p:sldMasterIdLst><p:sldMasterId id='2147483648' r:id='m1'/><p:sldMasterId id='2147483649' r:id='m2'/></p:sldMasterIdLst><p:sldIdLst><p:sldId id='256' r:id='s2'/><p:sldId id='257' r:id='s1'/></p:sldIdLst><p:embeddedFontLst><p:embeddedFont><p:font typeface='Embedded Company'/><p:regular r:id='e1'/></p:embeddedFont></p:embeddedFontLst></p:presentation>";
        parts["ppt/_rels/presentation.xml.rels"] = Rel(Link("s1", "slide", "slides/slide1.xml"), Link("s2", "slide", "slides/slide2.xml"), Link("m1", "slideMaster", "slideMasters/slideMaster1.xml"), Link("m2", "slideMaster", "slideMasters/slideMaster2.xml"));
        parts["ppt/slides/slide1.xml"] = Slide(Shape("Título Montserrat", "", "title") + Shape("Corpo Roboto", "", "body") + Shape("Fonte direta", "<a:rPr b='1' i='1'><a:latin typeface='Poppins Extra Bold'/></a:rPr>", null) + Shape("日本語", "<a:rPr lang='ja-JP'/>", "body"));
        parts["ppt/slides/slide2.xml"] = Slide(Shape("Título Lato", "", "title") + Shape("Corpo Open Sans", "", "body") + Shape("\uF0A7", "<a:rPr><a:sym typeface='Wingdings'/></a:rPr>", null));
        parts["ppt/slides/_rels/slide1.xml.rels"] = Rel(Link("l", "slideLayout", "../slideLayouts/slideLayout1.xml"), Link("n", "notesSlide", "../notesSlides/notesSlide1.xml"));
        parts["ppt/slides/_rels/slide2.xml.rels"] = Rel(Link("l", "slideLayout", "../slideLayouts/slideLayout2.xml"), Link("c", "chart", "../charts/chart1.xml"));
        for (int i = 1; i <= 2; i++)
        {
            parts["ppt/slideLayouts/slideLayout" + i + ".xml"] = "<p:sldLayout xmlns:p='" + P + "' xmlns:a='" + A + "'><p:cSld><p:spTree/></p:cSld></p:sldLayout>";
            parts["ppt/slideLayouts/_rels/slideLayout" + i + ".xml.rels"] = Rel(Link("m", "slideMaster", "../slideMasters/slideMaster" + i + ".xml"));
            parts["ppt/slideMasters/slideMaster" + i + ".xml"] = Master();
            parts["ppt/slideMasters/_rels/slideMaster" + i + ".xml.rels"] = Rel(Link("t", "theme", "../theme/theme" + i + ".xml"));
        }
        parts["ppt/theme/theme1.xml"] = Theme("Montserrat", "Roboto");
        parts["ppt/theme/theme2.xml"] = Theme("Lato", "Open Sans");
        parts["ppt/notesSlides/notesSlide1.xml"] = Slide(Shape("Notas", "<a:rPr><a:latin typeface='Note Font'/></a:rPr>", null));
        parts["ppt/charts/chart1.xml"] = "<c:chartSpace xmlns:c='http://schemas.openxmlformats.org/drawingml/2006/chart' xmlns:a='" + A + "'><c:txPr><a:p><a:r><a:rPr><a:latin typeface='+mn-lt'/></a:rPr><a:t>Chart</a:t></a:r></a:p></c:txPr></c:chartSpace>";
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
            foreach (var item in parts)
                using (var w = new StreamWriter(zip.CreateEntry(item.Key).Open(), new UTF8Encoding(false)))
                    w.Write(strict ? item.Value.Replace(P, "http://purl.oclc.org/ooxml/presentationml/main").Replace(A, "http://purl.oclc.org/ooxml/drawingml/main") : item.Value);
    }
    static FontUse Font(FontReport report, string name) { return report.Fonts.Single(x => x.Name == name); }
    static void ScanTests(string root)
    {
        string file = Path.Combine(root, "multi.pptx"); Fixture(file, false);
        var original = File.ReadAllBytes(file); var r = Scanner.Scan(file, CancellationToken.None);
        Check(r.SlideCount == 2, "slide count");
        Check(Font(r, "Montserrat").UsedInText && Font(r, "Montserrat").Slides.SequenceEqual(new[] { 2 }), "major theme uses slide order rather than filenames");
        Check(Font(r, "Roboto").UsedInText && Font(r, "Roboto").Slides.SequenceEqual(new[] { 2 }), "body theme inheritance");
        Check(Font(r, "Lato").Slides.SequenceEqual(new[] { 1 }), "multiple master themes");
        Check(Font(r, "Open Sans").Slides.SequenceEqual(new[] { 1 }) && Font(r, "Open Sans").Locations.Contains("ppt/charts/chart1.xml"), "chart inherits the attached slide's theme");
        Check(Font(r, "Note Font").Slides.SequenceEqual(new[] { 2 }), "notes attached to ordered slide");
        Check(Font(r, "Poppins Extra Bold").Styles.Contains("Negrito itálico"), "explicit font and style");
        Check(!Font(r, "Unused Chinese Theme").UsedInText, "theme script fallback must not be classified as used");
        Check(Font(r, "Noto Serif JP").UsedInText && !Font(r, "Noto Sans JP").UsedInText, "Japanese script mapped through language");
        Check(Font(r, "Embedded Company").Embedded, "embedded font detection");
        Check(Font(r, "Wingdings").UsedInText, "symbol font");
        Check(!r.Fonts.Any(x => x.Name.StartsWith("+")), "theme aliases are not font names");
        Check(File.ReadAllBytes(file).SequenceEqual(original), "scanner leaves presentation bytes untouched");
        string strict = Path.Combine(root, "strict.pptx"); Fixture(strict, true);
        Check(Scanner.Scan(strict, CancellationToken.None).Fonts.Select(x => x.Name).SequenceEqual(r.Fonts.Select(x => x.Name)), "strict Open XML");
        Throws<InvalidDataException>(() => Scanner.Scan("old.ppt", CancellationToken.None), "legacy PPT format should explain conversion");
        var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        Throws<OperationCanceledException>(() => Scanner.Scan(file, cancelled.Token), "scan cancellation");
    }
    static string Tree(params string[] paths)
    {
        return Reports.Json().Serialize(new { truncated = false, tree = paths.Select(x => new { type = "blob", path = x }).ToArray() });
    }
    static FakeHttp HttpFixture()
    {
        var http = new FakeHttp();
        http.Text(Catalog.GoogleTreeUrl, Tree("ofl/roboto/METADATA.pb", "ofl/roboto/Roboto[wght].ttf", "ofl/roboto/Unused.ttf", "ofl/roboto/OFL.txt", "ofl/poppins/METADATA.pb", "ofl/poppins/Poppins-Regular.ttf", "ofl/poppins/OFL.txt"));
        http.Text(Catalog.FontsourceListUrl, "{\"roboto\":\"Roboto\",\"poppins\":\"Poppins\",\"special-font\":\"Special Font\"}");
        http.Text(Catalog.FontshareListUrl, "{\"fonts\":[{\"name\":\"Satoshi\",\"slug\":\"satoshi\"}],\"total\":1}");
        http.Text("https://raw.githubusercontent.com/google/fonts/main/ofl/roboto/METADATA.pb", "name: \"Roboto\"\nfonts {\n  filename: \"Roboto[wght].ttf\"\n}\n");
        http.Text("https://raw.githubusercontent.com/google/fonts/main/ofl/roboto/OFL.txt", "Fixture licence text (not a real distributed font)");
        string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
        http.Data["https://raw.githubusercontent.com/google/fonts/main/ofl/roboto/Roboto%5Bwght%5D.ttf"] = File.ReadAllBytes(local);
        return http;
    }
    static void CatalogTests(string root)
    {
        var http = HttpFixture(); var c = new Catalog(http, null); c.Load(CancellationToken.None, delegate { }, false);
        Check(c.Complete, "all three catalogs loaded independently");
        var f = new FontUse { Name = "Roboto", UsedInText = true }; c.ResolveOne(f);
        Check(f.GoogleId == "roboto" && f.FontsourceId == "roboto", "exact dual catalog match");
        var style = new FontUse { Name = "Poppins Extra Bold" }; c.ResolveOne(style);
        Check(style.GoogleId == "poppins" && style.MatchNote != null, "style suffix matches declared family with an explanation");
        var unknown = new FontUse { Name = "Roboto Similar" }; c.ResolveOne(unknown);
        Check(!unknown.Found && unknown.Status == "Não encontrada nos catálogos", "no fuzzy automatic replacements");
        var second = new FontUse { Name = "Special Font" }; c.ResolveOne(second);
        Check(second.FontsourceId == "special-font" && second.GoogleId == null, "Fontsource only family");
        var share = new FontUse { Name = "Satoshi Bold", UsedInText = true }; c.ResolveOne(share);
        Check(share.FontshareId == "satoshi" && share.Source == "Fontshare", "Fontshare-only family and style suffix");
        Check(share.AdobeSearchUrl == "https://fonts.adobe.com/search?query=Satoshi" && share.AdobeStatus.Contains("manual"), "Adobe fallback searches family without weight suffix and does not claim confirmed availability");
        c.ParseFontshare("{\"count\":1,\"has_more\":false,\"fonts\":[{\"name\":\"Be Vietnam Pro\",\"slug\":\"beVietnam-pro\"}],\"count_total\":1}");
        Check(c.FontshareFamilies["beVietnam-pro"] == "Be Vietnam Pro", "real Fontshare mixed-case slug must not reject the entire catalog");
        var mixedCase = new FontUse { Name = "Be Vietnam Pro" }; c.ResolveOne(mixedCase);
        Check(mixedCase.FontshareId == "beVietnam-pro", "retain provider identifier casing when constructing download link");
        Throws<InvalidDataException>(() => c.ParseFontshare("{\"has_more\":true,\"fonts\":[{\"name\":\"Satoshi\",\"slug\":\"satoshi\"}]}"), "real Fontshare pagination cannot silently claim completeness");
        Throws<InvalidDataException>(() => c.ParseFontshare("{\"count_total\":100,\"fonts\":[{\"name\":\"Satoshi\",\"slug\":\"satoshi\"}]}"), "real Fontshare count_total is validated");
        Throws<InvalidDataException>(() => c.ParseFontshare("{\"fonts\":[{\"name\":\"Satoshi\",\"slug\":\"satoshi\"}],\"total\":100}"), "partial Fontshare catalog rejected");
        c.ParseFontshare("[{\"name\":\"Satoshi\",\"slug\":\"satoshi\"}]");
        Check(c.FontshareFamilies["satoshi"] == "Satoshi", "bare array Fontshare response supported");
        var assets = c.GoogleAssets(f, CancellationToken.None);
        Check(assets.Count(x => !x.IsLicense) == 1 && assets.Any(x => x.IsLicense), "Google uses published metadata faces and includes license");
        Check(assets.All(x => !x.Url.Contains("Unused.ttf")) && assets.Any(x => x.Url.Contains("%5B")), "ignore unpublished font files and encode brackets");
        Throws<InvalidDataException>(() => c.ParseGoogle("{\"truncated\":true,\"tree\":[]}"), "truncated catalog must not give false not found");
        http.Data.Remove(Catalog.GoogleTreeUrl); var offline = new Catalog(http, null); offline.Load(CancellationToken.None, delegate { }, false);
        Check(!offline.GoogleAvailable && offline.FontsourceAvailable, "one provider can fail independently");
        var missing = new FontUse { Name = "Enterprise Font" }; offline.ResolveOne(missing);
        Check(missing.Status == "Consulta incompleta", "network failure is not font absence");
        var installedMissing = new FontUse { Name = "Enterprise Installed", Installed = true };
        offline.ResolveOne(installedMissing);
        Check(installedMissing.Status.StartsWith("Instalada") && installedMissing.Status.Contains("parcial"), "an installed font is distinguished from missing fonts during provider failure");
        c.ResolveOne(installedMissing);
        Check(installedMissing.Status == "Instalada • sem download", "font installation remains visible when not found online");
        Check(c.Diagnostics.Contains("Fontshare") && c.Summary.Contains("OK"), "per-provider diagnostics are available");
        var fs = Catalog.ParseFontsourceAssets("{\"family\":\"Special Font\",\"variants\":{\"400\":{\"normal\":{\"latin\":{\"url\":{\"ttf\":\"https://cdn.jsdelivr.net/fontsource/fonts/special-font@latest/latin-400-normal.ttf\"}}}}}}", second);
        Check(fs.Count == 1 && fs[0].Subset == "latin", "Fontsource TTF metadata");
        Throws<InvalidDataException>(() => Catalog.ParseFontsourceAssets("{\"family\":\"Special Font\",\"variants\":{\"400\":{\"normal\":{\"latin\":{\"url\":{\"woff2\":\"https://cdn.jsdelivr.net/font.woff2\"}}}}}}", second), "WOFF2-only family is reported instead of falsely downloaded");
        Throws<InvalidDataException>(() => FontHttp.ValidateUrl("https://cdn.jsdelivr.net.evil.test/font.ttf"), "no unexpected download domains");
        Throws<InvalidDataException>(() => FontHttp.ValidateUrl("http://cdn.jsdelivr.net/font.ttf"), "HTTPS required");
        Throws<InvalidDataException>(() => Downloads.ValidateFont(Encoding.UTF8.GetBytes("<html>Server error page is not a font.</html>")), "reject HTML as font");
        Downloads.ValidateFont(http.Data["https://raw.githubusercontent.com/google/fonts/main/ofl/roboto/Roboto%5Bwght%5D.ttf"]); assertions++;
        var report = new FontReport { Presentation = "test.pptx", Fonts = new List<FontUse> { f } };
        string folder = Path.Combine(root, "downloads");
        new Downloads(http, c).Download(report, report.Fonts, folder, CancellationToken.None, delegate { });
        Check(f.Status == "Baixada" && f.DownloadedFiles.Count == 2, "download actual valid font and license with fake transport");
        Check(File.Exists(Path.Combine(folder, "manifesto-downloads.json")) && File.Exists(Path.Combine(folder, "relatorio-fontes.csv")), "provenance and reports saved");
        http.Data["https://raw.githubusercontent.com/google/fonts/main/ofl/roboto/Roboto%5Bwght%5D.ttf"] = Encoding.UTF8.GetBytes("<html>Rate limited font download.</html>");
        new Downloads(http, c).Download(report, report.Fonts, Path.Combine(root, "bad-download"), CancellationToken.None, delegate { });
        Check(f.Status == "Falha no download" && f.DownloadedFiles.Count == 1, "invalid font cannot count as successful family");
        byte[] realFont = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf"));
        string shareUrl = "https://api.fontshare.com/v2/fonts/download/satoshi";
        http.Data[shareUrl] = Archive(new Dictionary<string, byte[]> { { "Fonts/TTF/Satoshi-Regular.ttf", realFont }, { "License/FFL.txt", Encoding.UTF8.GetBytes("Test licence only") }, { "Fonts/Web/Satoshi.woff2", new byte[] { 1, 2, 3 } } });
        var shareAssets = c.FontshareAssets(share, CancellationToken.None);
        Check(shareAssets.Count == 2 && shareAssets.Any(x => x.IsLicense), "Fontshare ZIP contains only desktop fonts and licenses");
        Check(shareAssets.All(x => x.Content != null && x.ArchiveEntry != null), "ZIP provenance and content retained");
        var shareReport = new FontReport { Presentation = "fontshare.pptx", Fonts = new List<FontUse> { share } };
        string shareFolder = Path.Combine(root, "fontshare-download");
        new Downloads(http, c).Download(shareReport, shareReport.Fonts, shareFolder, CancellationToken.None, delegate { });
        Check(share.Status == "Baixada" && share.DownloadedFiles.Count == 2, "Fontshare family download end to end with simulated HTTP");
        Check(File.ReadAllText(Path.Combine(shareFolder, "manifesto-downloads.json")).Contains("Fonts/TTF/Satoshi-Regular.ttf"), "manifest records original ZIP entry");
        Check(File.ReadAllText(Path.Combine(shareFolder, "relatorio-fontes.csv")).Contains("search?query=Satoshi"), "report includes normalized Adobe search links");
        Throws<InvalidDataException>(() => Catalog.ParseFontshareZip(Archive(new Dictionary<string, byte[]> { { "../unsafe.ttf", realFont } }), shareUrl, CancellationToken.None), "ZIP traversal refused");
        Throws<InvalidDataException>(() => Catalog.ParseFontshareZip(Archive(new Dictionary<string, byte[]> { { "webfont.woff2", new byte[] { 1, 2, 3 } } }), shareUrl, CancellationToken.None), "web-only ZIP does not count as desktop download");
        var missingShareHttp = HttpFixture(); missingShareHttp.Data.Remove(Catalog.FontshareListUrl);
        var missingShare = new Catalog(missingShareHttp, null); missingShare.Load(CancellationToken.None, delegate { }, false);
        missingShare.ResolveOne(unknown);
        Check(unknown.Status == "Consulta incompleta", "Fontshare network failure is not absence");
        var cached = new Catalog(HttpFixture(), Path.Combine(root, "cache")); cached.Load(CancellationToken.None, delegate { }, false);
        var fromCache = new Catalog(new FakeHttp(), Path.Combine(root, "cache")); fromCache.Load(CancellationToken.None, delegate { }, false);
        Check(fromCache.Complete, "fresh cache supports all three catalogs without network");
        Check(AdobeLinks.Resolve("Gotham Light").Url.StartsWith("https://fonts.adobe.com/fonts/gotham#"), "Gotham Light opens verified family and face");
        Check(AdobeLinks.Resolve("Gotham-Bold").Label == "Ver estilo", "PostScript-style Gotham weight matches the confirmed face");
        Check(AdobeLinks.Resolve("Gotham Rounded").Label == "Buscar", "do not misidentify a different Gotham family");
        var legacyHelvetica = AdobeLinks.Resolve("HelveticaNeueLT Std Thin Cn");
        Check(legacyHelvetica.Url == "https://fonts.adobe.com/fonts/helvetica-neue" && legacyHelvetica.Description.Contains("não foi confirmado"), "legacy Helvetica LT Std is related to Adobe family without falsely claiming identical variant");
        Check(AdobeLinks.Resolve("Helvetica Neue LT Pro 35 Thin").Label == "Ver estilo", "confirmed Helvetica LT Pro face opens direct page");
        Throws<ArgumentOutOfRangeException>(() => PowerPointSlideNavigator.Show("unused.pptx", 0), "invalid slide number rejected before starting PowerPoint");
    }
    static void MicrosoftTests(string root)
    {
        foreach (string name in new[] { "Aptos", "Aptos Display", "Aptos-Display-Bold-Italic", "APTOS SEMIBOLD", "Aptos Extra Bold Italic", "Aptos Narrow Regular", "Aptos Serif Bold", "Aptos Mono Italic" })
            Check(MicrosoftFonts.DownloadPage(name) == MicrosoftFonts.AptosDownloadPage, "Microsoft maps verified Aptos face: " + name);
        foreach (string name in new[] { "Arial", "Aptos Display Light", "Aptos Similar", "Aptos Condensed", "", null })
            Check(MicrosoftFonts.DownloadPage(name) == null, "no unverified Microsoft match for: " + name);
        var font = new FontUse { Name = "Aptos Display", UsedInText = true };
        new Catalog(new FakeHttp(), null).ResolveOne(font);
        Check(font.Status.Contains("Microsoft") && font.Status != "Consulta incompleta", "Microsoft link is usable independently of catalog availability");
        Check(!font.Found && font.Source.Contains("Microsoft") && font.MicrosoftLinkLabel == "Baixar", "official page is separate from automatic catalog download");
        font.Installed = true; new Catalog(new FakeHttp(), null).ResolveOne(font);
        Check(font.Status.StartsWith("Instalada"), "installed Aptos retains both installed status and Microsoft link");
        var report = new FontReport { Presentation = Path.Combine(root, "multi.pptx"), Fonts = new List<FontUse> { font } };
        string folder = Path.Combine(root, "microsoft-report"); Reports.Save(report, folder);
        foreach (string name in new[] { "relatorio-fontes.csv", "relatorio-fontes.json", "LEIA-RELATORIO.txt" })
            Check(File.ReadAllText(Path.Combine(folder, name)).Contains(MicrosoftFonts.AptosDownloadPage), "official Microsoft link retained in " + name);
        var bundle = LocalFontBundle.Create(report, new LocalFontInventory(), CancellationToken.None, delegate { });
        using (var zip = ZipFile.OpenRead(bundle.ArchivePath))
        using (var reader = new StreamReader(zip.GetEntry("LEIA-ME.txt").Open()))
            Check(reader.ReadToEnd().Contains(MicrosoftFonts.AptosDownloadPage), "local font ZIP retains the official download link for the destination computer");
    }
    static byte[] Archive(Dictionary<string, byte[]> files)
    {
        using (var output = new MemoryStream())
        {
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
                foreach (var file in files)
                    using (var stream = zip.CreateEntry(file.Key).Open()) stream.Write(file.Value, 0, file.Value.Length);
            return output.ToArray();
        }
    }
    static T Field<T>(MainForm form, string name) { return (T)typeof(MainForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form); }
    static void PumpUntil(Func<bool> done)
    {
        var timer = Stopwatch.StartNew();
        while (!done() && timer.ElapsedMilliseconds < 15000) { Application.DoEvents(); Thread.Sleep(3); }
        Check(done(), "asynchronous presentation loading must finish without blocking the UI");
    }
    static void LoadPresentation(MainForm form, string path)
    {
        var task = (Task)typeof(MainForm).GetMethod("Analyze", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, new object[] { path });
        PumpUntil(() => task.IsCompleted); task.GetAwaiter().GetResult();
    }
    static void DropPresentation(MainForm form, string path)
    {
        var data = new DataObject(DataFormats.FileDrop, new[] { path });
        var args = new DragEventArgs(data, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.Copy);
        typeof(Control).GetMethod("OnDragDrop", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, new object[] { args });
    }
    static void RepeatedPresentationTests(string root)
    {
        using (var form = new MainForm(null))
        {
            form.CreateControl(); var handle = form.Handle;
            Field<CheckBox>(form, "onlineSearch").Checked = false;
            string first = Path.Combine(root, "multi.pptx"), second = Path.Combine(root, "strict.pptx");
            for (int i = 0; i < 10; i++)
            {
                string path = i % 2 == 0 ? first : second;
                LoadPresentation(form, path);
                Check(Field<FontReport>(form, "report").Presentation == path, "second and later PPT replace the active report");
                Check(!Field<bool>(form, "busy") && !Field<bool>(form, "filling"), "presentation switch always restores the UI state");
                Check(Field<TextBox>(form, "filter").Text == "" && Field<HashSet<string>>(form, "selected").Count == 0, "filters and old download selections do not leak into the next PPT");
                Field<TextBox>(form, "filter").Text = "Roboto";
            }
            var previous = Field<FontReport>(form, "report");
            DropPresentation(form, first);
            Check(object.ReferenceEquals(Field<FontReport>(form, "report"), previous), "drag/drop returns before clearing the previous report");
            PumpUntil(() => Field<FontReport>(form, "report") != null && Field<FontReport>(form, "report").Presentation == first && !Field<bool>(form, "busy"));
            DropPresentation(form, second);
            PumpUntil(() => Field<FontReport>(form, "report") != null && Field<FontReport>(form, "report").Presentation == second && !Field<bool>(form, "busy"));
            Check(Field<DataGridView>(form, "grid").Rows.Count > 0, "two actual drop events leave the new table populated");
            typeof(MainForm).GetField("report", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, null);
            typeof(MainForm).GetMethod("ShowDetails", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, null);
            Check(!Field<Button>(form, "showSlide").Enabled && Field<ComboBox>(form, "slideChoice").Items.Count == 0, "selection callback tolerates a report being reset while rows still exist");
            form.PerformLayout();
            var panel = (TableLayoutPanel)Field<Label>(form, "catalogStatus").Parent;
            Check(panel.RowCount == 1 && panel.GetRowHeights()[0] > 0, "catalog diagnosis line has an explicit visible row");
        }
    }
    static void LocalPackageTests(string root)
    {
        string localArial = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
        var inventory = new LocalFontInventory(); inventory.Add(localArial, null);
        Check(inventory.Files.Count == 1 && inventory.Find("Arial").Count == 1, "read actual installed font family from internal name table");
        Check(inventory.Find("ArialMT").Count == 1, "PostScript font name match");
        Check(inventory.Find("Arial Something Unrelated").Count == 0, "local font matches are exact");
        inventory.Add(localArial, "Arial Test Alias");
        Check(inventory.Files.Count == 1 && inventory.Find("Arial Test Alias").Count == 1, "deduplicate registry path and retain registered aliases");
        string disguised = Path.Combine(root, "renamed-file.ttf"); File.Copy(localArial, disguised);
        var renamed = new LocalFontInventory(); renamed.Add(disguised, null);
        Check(renamed.Find("Arial").Count == 1, "font file name is not required to match the family name");
        string adobe = @"C:\Users\Example\AppData\Roaming\Adobe\CoreSync\plugins\livetype\r\PrivateFont.otf";
        inventory.Add(adobe, "Adobe Managed Family");
        Check(inventory.Find("Adobe Managed Family").Single().AdobeManaged, "recognize managed Adobe font paths without reading their cache");
        Check(!LocalFontInventory.IsAdobeManaged(@"C:\Windows\Fonts\AdobeGaramond.otf"), "Adobe in a font file name does not imply a Creative Cloud font");
        var report = new FontReport
        {
            Presentation = Path.Combine(root, "multi.pptx"),
            Fonts = new List<FontUse> {
                new FontUse { Name = "Arial", UsedInText = true, Installed = true },
                new FontUse { Name = "ArialMT", UsedInText = true, Installed = true },
                new FontUse { Name = "Adobe Managed Family", UsedInText = true, Installed = true },
                new FontUse { Name = "Missing Corporate Family", UsedInText = true }
            }
        };
        byte[] source = File.ReadAllBytes(report.Presentation);
        var result = LocalFontBundle.Create(report, inventory, CancellationToken.None, delegate { });
        Check(result.ArchivePath == Path.Combine(root, "multi_Fontes.zip"), "ZIP is named after the presentation and placed beside it");
        Check(result.FilesPacked == 1 && result.FontsPacked == 2 && result.FontsPending == 2, "deduplicate one file across two references and count pending fonts");
        using (var zip = ZipFile.OpenRead(result.ArchivePath))
        {
            Check(zip.Entries.Count(e => e.FullName.StartsWith("Fontes/")) == 1, "ZIP only includes matched local font binaries");
            var fontEntry = zip.Entries.Single(e => e.FullName.EndsWith("arial.ttf"));
            using (var stream = fontEntry.Open())
            using (var buffer = new MemoryStream())
            { stream.CopyTo(buffer); Check(buffer.ToArray().SequenceEqual(File.ReadAllBytes(localArial)), "packaged font bytes are identical to the source"); }
            Check(zip.GetEntry("relatorio-pacote.json") != null && zip.GetEntry("manifesto-arquivos.json") != null && zip.GetEntry("COMO-INSTALAR.txt") != null, "ZIP includes inventory, provenance and install instructions");
            using (var reader = new StreamReader(zip.GetEntry("LEIA-ME.txt").Open()))
            { string text = reader.ReadToEnd(); Check(text.Contains("Adobe Fonts — ativar no destino") && text.Contains("Missing Corporate Family"), "Adobe and unavailable fonts are explained in package report"); }
        }
        Check(File.ReadAllBytes(report.Presentation).SequenceEqual(source), "packaging preserves original presentation bytes");
        var next = LocalFontBundle.Create(report, inventory, CancellationToken.None, delegate { });
        Check(next.ArchivePath == Path.Combine(root, "multi_Fontes_2.zip") && File.Exists(result.ArchivePath), "an existing ZIP is preserved");
        var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        Throws<OperationCanceledException>(() => LocalFontBundle.Create(report, inventory, cancelled.Token, delegate { }), "cancelled package is not created");
        var midCancel = new CancellationTokenSource();
        Throws<OperationCanceledException>(() => LocalFontBundle.Create(report, inventory, midCancel.Token, delegate { midCancel.Cancel(); }), "mid-package cancellation");
        Check(!Directory.GetFiles(root, ".ppt-fontes-*.tmp").Any() && !File.Exists(Path.Combine(root, "multi_Fontes_3.zip")), "no incomplete archives remain after cancellation");
        report.SourceModifiedTicks = new FileInfo(report.Presentation).LastWriteTimeUtc.AddSeconds(-5).Ticks;
        Throws<IOException>(() => LocalFontBundle.Create(report, inventory, CancellationToken.None, delegate { }), "stale presentation analysis cannot produce a misleading package");
        using (var invalid = new MemoryStream(Encoding.UTF8.GetBytes("not a font and not a name table")))
            Throws<InvalidDataException>(() => LocalFontInventory.ReadMetadata(invalid), "invalid local binary refused");
        var actual = LocalFontInventory.Discover(CancellationToken.None, delegate { });
        Check(actual.Files.Count > 0 && actual.Find("Arial").Count > 0, "discover real system and per-user installed font files");
        string collection = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "cambria.ttc");
        if (File.Exists(collection))
        {
            var ttcInventory = new LocalFontInventory(); ttcInventory.Add(collection, null);
            Check(ttcInventory.Find("Cambria").Count == 1, "read actual TTC collection names");
            var ttcReport = new FontReport { Presentation = Path.Combine(root, "multi.pptx"), Fonts = new List<FontUse> { new FontUse { Name = "Cambria", UsedInText = true } } };
            var ttcResult = LocalFontBundle.Create(ttcReport, ttcInventory, CancellationToken.None, delegate { });
            using (var archive = ZipFile.OpenRead(ttcResult.ArchivePath))
            {
                Check(archive.Entries.Any(x => x.FullName.EndsWith(".ttc")), "TTC collection retained without conversion");
                using (var reader = new StreamReader(archive.GetEntry("manifesto-arquivos.json").Open())) Check(reader.ReadToEnd().Contains("\"Collection\":true"), "report identifies collection fonts");
            }
        }
    }
    static void UiTests(string root, string screenshot)
    {
        Application.EnableVisualStyles();
        using (var form = new MainForm(null))
        {
            form.CreateControl();
            var r = Scanner.Scan(Path.Combine(root, "multi.pptx"), CancellationToken.None);
            r.Fonts.Add(new FontUse { Name = "Aptos Display", UsedInText = true });
            var c = new Catalog(HttpFixture(), null); c.Load(CancellationToken.None, delegate { }, false); c.Resolve(r, CancellationToken.None);
            typeof(MainForm).GetField("report", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, r);
            typeof(MainForm).GetField("catalog", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, c);
            Field<TextBox>(form, "pathBox").Text = "Demo_Fontes.pptx";
            typeof(MainForm).GetMethod("FillGrid", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, null);
            var grid = Field<DataGridView>(form, "grid");
            Check(!grid.Rows.Cast<DataGridViewRow>().Any(x => ((FontUse)x.Tag).Name == "Unused Chinese Theme"), "UI hides theme-only noise by default");
            Field<CheckBox>(form, "showDeclared").Checked = true;
            Check(grid.Rows.Count == r.Fonts.Count, "all declared fonts remain available in UI");
            Field<TextBox>(form, "filter").Text = "Roboto";
            Check(grid.Rows.Count == 1, "font name filter");
            Field<TextBox>(form, "filter").Text = "";
            Field<CheckBox>(form, "showDeclared").Checked = false;
            typeof(MainForm).GetMethod("Mark", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, new object[] { false });
            Check(Field<Button>(form, "download").Enabled, "found fonts can be marked for download");
            Check(grid.Columns["Adobe"] is DataGridViewLinkColumn, "Adobe search column exists independently of downloads");
            Check(Field<Button>(form, "adobe").Enabled && Field<Button>(form, "recheckInstalled").Enabled, "Adobe activation and installed recheck controls");
            Check(Field<Button>(form, "packLocal").Enabled, "local ZIP button is enabled after analysis");
            Check(grid.Columns["Microsoft"] is DataGridViewLinkColumn, "Microsoft official download column exists");
            Field<TextBox>(form, "filter").Text = "Aptos Display";
            Check(grid.Rows.Count == 1 && (string)grid.Rows[0].Cells["Microsoft"].Value == "Baixar" && Field<Button>(form, "microsoft").Enabled, "Aptos Display enables official Microsoft action");
            Check(Field<TextBox>(form, "details").Text.Contains(MicrosoftFonts.AptosDownloadPage), "font details show exact official Microsoft page");
            Field<TextBox>(form, "filter").Text = "Roboto";
            Check(!Field<Button>(form, "microsoft").Enabled, "Microsoft button disables for fonts without a verified Microsoft package");
            typeof(MainForm).GetField("catalog", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, null);
            typeof(MainForm).GetMethod("UpdateControls", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, null);
            Check(Field<Button>(form, "packLocal").Enabled && !Field<Button>(form, "download").Enabled, "local ZIP does not depend on online catalogs or download selection");
            Check(Field<CheckBox>(form, "onlineSearch").Checked, "online search retains its default and can be disabled for local-only analysis");
            Field<TextBox>(form, "filter").Text = "Roboto";
            Check(Field<ComboBox>(form, "slideChoice").Items.Cast<int>().SequenceEqual(new[] { 2 }), "font navigation uses actual presentation slide order");
            Check(Field<Button>(form, "showSlide").Enabled && !Field<Button>(form, "previousSlide").Enabled && !Field<Button>(form, "nextSlide").Enabled, "single-occurrence slide navigation state");
            Field<TextBox>(form, "filter").Text = "no-results-for-this-font";
            Check(!Field<Button>(form, "showSlide").Enabled && !Field<Button>(form, "microsoft").Enabled, "empty font filter cannot use a stale slide or Microsoft link");
            Field<TextBox>(form, "filter").Text = "";
            if (screenshot != null)
            {
                form.Show(); Application.DoEvents();
                using (var image = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(image, form.ClientRectangle); image.Save(screenshot); }
                form.Hide();
            }
        }
    }
    [STAThread]
    public static int Main(string[] args)
    {
        string root = Path.Combine(Path.GetTempPath(), "ppt-fontes-tests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        try
        {
            ScanTests(root); CatalogTests(root); LocalPackageTests(root); MicrosoftTests(root); UiTests(root, args.Length > 0 ? args[0] : null); RepeatedPresentationTests(root);
            Console.WriteLine("PASS: " + assertions + " assertions (scanner, catalogs, downloads, local ZIP, cache and WinForms)"); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { Directory.Delete(root, true); }
    }
}
