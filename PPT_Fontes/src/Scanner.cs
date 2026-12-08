using System;
using System.Collections.Generic;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace PptFontes
{
    public sealed class Scanner
    {
        static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
        readonly Dictionary<string, XDocument> docs = new Dictionary<string, XDocument>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, FontUse> fonts = new Dictionary<string, FontUse>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int> slideNumbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, List<string>> relatedSlides = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        FontReport report;
        CancellationToken cancel;
        public static FontReport Scan(string path, CancellationToken cancellation)
        {
            return new Scanner().Run(path, cancellation);
        }
        FontReport Run(string path, CancellationToken cancellation)
        {
            cancel = cancellation; report = new FontReport { Presentation = Path.GetFullPath(path) };
            if (File.Exists(path)) { var source = new FileInfo(path); report.SourceBytes = source.Length; report.SourceModifiedTicks = source.LastWriteTimeUtc.Ticks; }
            if (new[] { ".ppt", ".pps", ".pot" }.Contains(Path.GetExtension(path).ToLowerInvariant()))
                throw new InvalidDataException("Este arquivo está no formato antigo .PPT. Abra no PowerPoint e salve uma cópia como .PPTX antes de analisar.");
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                if (zip.GetEntry("ppt/presentation.xml") == null) throw new InvalidDataException("O arquivo não é uma apresentação PPTX válida, ou está protegido por senha.");
                long total = 0;
                foreach (var e in zip.Entries)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (!e.FullName.StartsWith("ppt/", StringComparison.OrdinalIgnoreCase) || !(e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || e.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase))) continue;
                    if (e.Length > 16 * 1024 * 1024 || (total += e.Length) > 160 * 1024 * 1024) throw new InvalidDataException("A estrutura XML excede o limite de leitura (16 MB por parte / 160 MB total).");
                    try
                    {
                        using (var input = e.Open())
                        using (var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16 * 1024 * 1024 }))
                        {
                            var document = XDocument.Load(reader);
                            // Strict Open XML uses different namespaces but the same element vocabulary.
                            foreach (var element in document.Descendants())
                            {
                                if (element.Name.NamespaceName == "http://purl.oclc.org/ooxml/drawingml/main") element.Name = A + element.Name.LocalName;
                                if (element.Name.NamespaceName == "http://purl.oclc.org/ooxml/presentationml/main") element.Name = P + element.Name.LocalName;
                            }
                            docs[e.FullName] = document;
                        }
                    }
                    catch (XmlException ex) { report.Warnings.Add("Não foi possível ler " + e.FullName + ": " + ex.Message); }
                }
            }
            MapSlides();
            foreach (var kv in docs.Where(k => !k.Key.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
            {
                cancel.ThrowIfCancellationRequested();
                string part = kv.Key;
                int number; slideNumbers.TryGetValue(part, out number);
                bool theme = part.StartsWith("ppt/theme", StringComparison.OrdinalIgnoreCase);
                bool auxiliary = part.StartsWith("ppt/charts/", StringComparison.OrdinalIgnoreCase) || part.StartsWith("ppt/diagrams/", StringComparison.OrdinalIgnoreCase);
                foreach (var node in kv.Value.Descendants().Where(x => x.Attribute("typeface") != null))
                {
                    string face = (string)node.Attribute("typeface");
                    if (string.IsNullOrWhiteSpace(face)) continue;
                    face = ResolveTheme(face, part, null);
                    Add(face, part, number, auxiliary, auxiliary ? "Gráfico / SmartArt" : null, node.Ancestors(P + "embeddedFont").Any());
                }
                if (theme) continue;
                if (part.StartsWith("ppt/charts/", StringComparison.OrdinalIgnoreCase) && !kv.Value.Descendants().Any(x => x.Attribute("typeface") != null))
                {
                    // Chart labels are usually c:v, not a:t. With no explicit face, use the minor theme font.
                    Add(ResolveTheme("+mn-lt", part, null), part, number, true, "Gráfico (tema)", false);
                }
                foreach (var text in kv.Value.Descendants(A + "t").Where(x => !string.IsNullOrWhiteSpace(x.Value)))
                {
                    var run = text.Parent;
                    var shape = text.Ancestors().FirstOrDefault(x => x.Name.LocalName == "sp" || x.Name.LocalName == "graphicFrame" || x.Name.LocalName == "cxnSp");
                    var paragraph = text.Ancestors(A + "p").FirstOrDefault();
                    var props = Properties(part, run, paragraph, shape).ToList();
                    var scripts = Scripts(text.Value);
                    string language = props.Select(x => (string)x.Attribute("lang")).FirstOrDefault(x => !string.IsNullOrEmpty(x));
                    foreach (var script in scripts)
                    {
                        string face = props.Select(x => x.Element(A + script)).Where(x => x != null).Select(x => (string)x.Attribute("typeface")).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                        if (string.IsNullOrWhiteSpace(face)) face = IsTitle(shape) ? "+mj-" + Code(script) : "+mn-" + Code(script);
                        face = ResolveTheme(face, part, language);
                        if (face == null && script != "latin")
                        {
                            var latin = props.Select(x => x.Element(A + "latin")).Where(x => x != null).Select(x => (string)x.Attribute("typeface")).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                            face = ResolveTheme(latin ?? (IsTitle(shape) ? "+mj-lt" : "+mn-lt"), part, language);
                        }
                        if (face == null)
                        {
                            Warn("Fonte herdada não resolvida em " + part + ". Confira o texto no PowerPoint."); continue;
                        }
                        bool bold = props.Select(x => (string)x.Attribute("b")).Where(x => x != null).Select(IsTrue).FirstOrDefault();
                        bool italic = props.Select(x => (string)x.Attribute("i")).Where(x => x != null).Select(IsTrue).FirstOrDefault();
                        Add(face, part, number, true, bold && italic ? "Negrito itálico" : bold ? "Negrito" : italic ? "Itálico" : "Regular", false);
                    }
                    var bullet = paragraph == null ? null : paragraph.Element(A + "pPr");
                    if (bullet != null && bullet.Element(A + "buChar") != null)
                    {
                        var b = bullet.Element(A + "buFont");
                        if (b != null) Add(ResolveTheme((string)b.Attribute("typeface"), part, language), part, number, true, "Marcador", false);
                    }
                }
            }
            foreach (var font in fonts.Values)
            {
                font.Slides = font.Slides.Distinct().OrderBy(x => x).ToList();
                font.Locations.Sort(StringComparer.OrdinalIgnoreCase);
            }
            report.Fonts = fonts.Values.OrderByDescending(x => x.UsedInText).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            RefreshInstalled(report);
            report.Warnings.Add("Textos convertidos em imagem, vídeo ou curvas não contêm informação de fonte pesquisável. Objetos OLE e documentos incorporados não são abertos.");
            report.Warnings.Add("A lista inclui declarações de temas, layouts, mestres, notas, gráficos e SmartArt. 'Texto' indica conteúdo textual identificado, inclusive texto auxiliar. A herança de estilos complexos pode exigir conferência no PowerPoint.");
            return report;
        }
        static bool IsTrue(string v) { return v == "1" || v == "true"; }
        static string Code(string script) { return script == "ea" ? "ea" : script == "cs" ? "cs" : "lt"; }
        static bool IsTitle(XElement shape)
        {
            var ph = shape == null ? null : shape.Descendants(P + "ph").FirstOrDefault();
            return ph != null && new[] { "title", "ctrTitle" }.Contains((string)ph.Attribute("type"));
        }
        IEnumerable<XElement> Properties(string part, XElement run, XElement paragraph, XElement shape)
        {
            if (run != null && run.Element(A + "rPr") != null) yield return run.Element(A + "rPr");
            int level = 1;
            var pPr = paragraph == null ? null : paragraph.Element(A + "pPr");
            if (pPr != null)
            {
                int n; if (int.TryParse((string)pPr.Attribute("lvl"), out n)) level = Math.Min(9, Math.Max(1, n + 1));
                if (pPr.Element(A + "defRPr") != null) yield return pPr.Element(A + "defRPr");
            }
            var body = paragraph == null ? null : paragraph.Parent;
            foreach (var x in ListStyle(body == null ? null : body.Element(A + "lstStyle"), level)) yield return x;
            string layout = Related(part, "slideLayout"), master = Related(layout ?? part, "slideMaster");
            var ph = shape == null ? null : shape.Descendants(P + "ph").FirstOrDefault();
            foreach (string parent in new[] { layout, master })
            {
                var match = Placeholder(parent, ph);
                if (match != null)
                {
                    var tx = match.Element(P + "txBody");
                    var defaultP = tx == null ? null : tx.Element(A + "p");
                    var defaultPr = defaultP == null ? null : defaultP.Element(A + "pPr");
                    if (defaultPr != null && defaultPr.Element(A + "defRPr") != null) yield return defaultPr.Element(A + "defRPr");
                    foreach (var x in ListStyle(tx == null ? null : tx.Element(A + "lstStyle"), level)) yield return x;
                }
            }
            XDocument m;
            string masterPart = master ?? (part.StartsWith("ppt/slideMasters/") ? part : Related(part, "notesMaster"));
            if (masterPart != null && docs.TryGetValue(masterPart, out m))
            {
                string style = IsTitle(shape) ? "titleStyle" : ph != null && new[] { "body", "subTitle", "obj" }.Contains((string)ph.Attribute("type") ?? "obj") ? "bodyStyle" : "otherStyle";
                var txStyle = m.Descendants(P + style).FirstOrDefault();
                foreach (var x in ListStyle(txStyle, level)) yield return x;
            }
            XDocument presentation;
            if (docs.TryGetValue("ppt/presentation.xml", out presentation))
                foreach (var x in ListStyle(presentation.Descendants(P + "defaultTextStyle").FirstOrDefault(), level)) yield return x;
            // Shape fontRef is the final theme fallback (major/minor).
            var fontRef = shape == null ? null : shape.Descendants(A + "fontRef").FirstOrDefault();
            if (fontRef != null)
            {
                string themePrefix = (string)fontRef.Attribute("idx") == "major" ? "+mj-" : "+mn-";
                yield return new XElement(A + "defRPr", new XElement(A + "latin", new XAttribute("typeface", themePrefix + "lt")), new XElement(A + "ea", new XAttribute("typeface", themePrefix + "ea")), new XElement(A + "cs", new XAttribute("typeface", themePrefix + "cs")));
            }
        }
        static IEnumerable<XElement> ListStyle(XElement style, int level)
        {
            if (style == null) yield break;
            foreach (string name in new[] { "lvl" + level + "pPr", "defPPr" })
            {
                var p = style.Element(A + name);
                if (p != null && p.Element(A + "defRPr") != null) yield return p.Element(A + "defRPr");
            }
        }
        XElement Placeholder(string part, XElement ph)
        {
            XDocument d; if (part == null || ph == null || !docs.TryGetValue(part, out d)) return null;
            string idx = (string)ph.Attribute("idx") ?? "0", type = (string)ph.Attribute("type") ?? "obj";
            var shapes = d.Descendants(P + "sp").Where(x => x.Descendants(P + "ph").Any()).ToList();
            return shapes.FirstOrDefault(x => x.Descendants(P + "ph").Any(p => ((string)p.Attribute("idx") ?? "0") == idx && ((string)p.Attribute("type") ?? "obj") == type))
                ?? shapes.FirstOrDefault(x => x.Descendants(P + "ph").Any(p => ((string)p.Attribute("idx") ?? "0") == idx));
        }
        string ResolveTheme(string face, string part, string language)
        {
            if (string.IsNullOrWhiteSpace(face)) return null;
            if (!face.StartsWith("+")) return face.Trim().TrimStart('@');
            if (!Regex.IsMatch(face, @"^\+m[jn]-(lt|ea|cs)$")) { Warn("Referência de tema não reconhecida: " + face + " em " + part); return null; }
            string themePart = ThemePart(part, new HashSet<string>());
            XDocument theme; if (themePart == null || !docs.TryGetValue(themePart, out theme)) return null;
            var scheme = theme.Descendants(A + "fontScheme").FirstOrDefault();
            var group = scheme == null ? null : scheme.Element(A + (face[2] == 'j' ? "majorFont" : "minorFont"));
            if (group == null) return null;
            string script = face.EndsWith("-ea") ? "ea" : face.EndsWith("-cs") ? "cs" : "latin";
            string value = group.Element(A + script) == null ? null : (string)group.Element(A + script).Attribute("typeface");
            if (!string.IsNullOrWhiteSpace(value)) return value;
            string scriptCode = null;
            if (language != null)
            {
                string l = language.ToLowerInvariant();
                if (l.StartsWith("ja")) scriptCode = "Jpan";
                else if (l.StartsWith("ko")) scriptCode = "Hang";
                else if (l.StartsWith("zh")) scriptCode = l.Contains("tw") || l.Contains("hk") || l.Contains("hant") ? "Hant" : "Hans";
                else if (l.StartsWith("ar") || l.StartsWith("fa") || l.StartsWith("ur")) scriptCode = "Arab";
                else if (l.StartsWith("he")) scriptCode = "Hebr";
                else if (l.StartsWith("th")) scriptCode = "Thai";
                else if (l.StartsWith("hi") || l.StartsWith("mr")) scriptCode = "Deva";
            }
            return scriptCode == null ? null : group.Elements(A + "font").Where(x => (string)x.Attribute("script") == scriptCode).Select(x => (string)x.Attribute("typeface")).FirstOrDefault();
        }
        string ThemePart(string part, HashSet<string> visited)
        {
            if (part == null || !visited.Add(part)) return null;
            if (part.StartsWith("ppt/theme", StringComparison.OrdinalIgnoreCase) && docs.ContainsKey(part)) return part;
            var direct = Related(part, "themeOverride") ?? Related(part, "theme");
            if (direct != null) return direct;
            foreach (var type in new[] { "slideLayout", "slideMaster", "notesMaster" })
            {
                var theme = ThemePart(Related(part, type), visited); if (theme != null) return theme;
            }
            List<string> slides;
            if (relatedSlides.TryGetValue(part, out slides))
                foreach (var slide in slides)
                {
                    var inherited = ThemePart(slide, visited); if (inherited != null) return inherited;
                }
            if (part != "ppt/presentation.xml") return ThemePart("ppt/presentation.xml", visited);
            // Presentation normally points to masters rather than directly to a theme.
            foreach (var master in Relations(part).Where(x => ((string)x.Attribute("Type") ?? "").EndsWith("/slideMaster")))
            {
                var theme = ThemePart(Target(part, (string)master.Attribute("Target")), visited); if (theme != null) return theme;
            }
            return null;
        }
        IEnumerable<XElement> Relations(string part)
        {
            if (part == null) return Enumerable.Empty<XElement>();
            int split = part.LastIndexOf('/'); string rel = part.Substring(0, split + 1) + "_rels/" + part.Substring(split + 1) + ".rels";
            XDocument d; return docs.TryGetValue(rel, out d) ? d.Root.Elements().Where(x => (string)x.Attribute("TargetMode") != "External") : Enumerable.Empty<XElement>();
        }
        string Related(string part, string kind)
        {
            var relation = Relations(part).FirstOrDefault(x => ((string)x.Attribute("Type") ?? "").EndsWith("/" + kind, StringComparison.Ordinal));
            return relation == null ? null : Target(part, (string)relation.Attribute("Target"));
        }
        static string Target(string source, string target)
        {
            if (target == null) return null;
            return Uri.UnescapeDataString(new Uri(new Uri("http://package/" + source), target).AbsolutePath.TrimStart('/'));
        }
        void MapSlides()
        {
            XDocument p;
            if (!docs.TryGetValue("ppt/presentation.xml", out p)) throw new InvalidDataException("Não foi possível ler a estrutura da apresentação.");
            var rels = Relations("ppt/presentation.xml").ToList(); int index = 0;
            foreach (var slide in p.Descendants(P + "sldId"))
            {
                string id = slide.Attributes().Where(x => x.Name.LocalName == "id" && x.Name.NamespaceName.Length > 0).Select(x => x.Value).FirstOrDefault();
                var r = rels.FirstOrDefault(x => (string)x.Attribute("Id") == id);
                if (r != null) slideNumbers[Target("ppt/presentation.xml", (string)r.Attribute("Target"))] = ++index;
            }
            report.SlideCount = index;
            foreach (var slide in slideNumbers.Keys)
                MapRelated(slide, slide, new HashSet<string>(), 0);
        }
        void MapRelated(string part, string slide, HashSet<string> seen, int depth)
        {
            if (depth > 4 || !seen.Add(part)) return;
            foreach (var r in Relations(part))
            {
                var type = (string)r.Attribute("Type") ?? "";
                if (!new[] { "/chart", "/diagramData", "/diagramDrawing", "/notesSlide" }.Any(type.EndsWith)) continue;
                string target = Target(part, (string)r.Attribute("Target"));
                List<string> uses; if (!relatedSlides.TryGetValue(target, out uses)) relatedSlides[target] = uses = new List<string>();
                uses.Add(slide); MapRelated(target, slide, seen, depth + 1);
            }
        }
        void Add(string face, string part, int slide, bool used, string style, bool embedded)
        {
            if (string.IsNullOrWhiteSpace(face)) return;
            FontUse f; string key = Names.Key(face); if (key.Length == 0) return;
            if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new FontUse { Name = face };
            f.UsedInText |= used; f.Embedded |= embedded;
            if (!f.Locations.Contains(part)) f.Locations.Add(part);
            if (slide > 0 && !f.Slides.Contains(slide)) f.Slides.Add(slide);
            List<string> related;
            if (relatedSlides.TryGetValue(part, out related)) foreach (var s in related) if (!f.Slides.Contains(slideNumbers[s])) f.Slides.Add(slideNumbers[s]);
            if (style != null && !f.Styles.Contains(style)) f.Styles.Add(style);
        }
        void Warn(string message) { if (!report.Warnings.Contains(message)) report.Warnings.Add(message); }
        static IEnumerable<string> Scripts(string text)
        {
            var result = new HashSet<string>();
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c) || char.IsPunctuation(c)) continue;
                result.Add(c >= 0xE000 && c <= 0xF8FF ? "sym" : c >= 0x2E80 && c <= 0xD7FF || c >= 0xF900 && c <= 0xFAFF ? "ea" : c >= 0x0590 && c <= 0x0DFF || c >= 0xFB1D && c <= 0xFEFC ? "cs" : "latin");
            }
            if (result.Count == 0) result.Add("latin");
            return result;
        }
        public static void RefreshInstalled(FontReport report)
        {
            using (var installed = new InstalledFontCollection())
            {
                var names = new HashSet<string>(installed.Families.Select(x => Names.Key(x.Name)), StringComparer.OrdinalIgnoreCase);
                foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
                {
                    try
                    {
                        using (var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts"))
                            if (key != null) foreach (var valueName in key.GetValueNames())
                            {
                                string display = Regex.Replace(valueName, @"\s*\((?:TrueType|OpenType)\)\s*$", "", RegexOptions.IgnoreCase);
                                // Registry also includes OTF faces absent from GDI's InstalledFontCollection.
                                names.Add(Names.Key(display));
                                foreach (var candidate in Names.FamilyCandidates(display)) names.Add(Names.Key(candidate));
                            }
                    }
                    catch (System.Security.SecurityException) { }
                    catch (UnauthorizedAccessException) { }
                }
                foreach (var f in report.Fonts) f.Installed = Names.FamilyCandidates(f.Name).Any(x => names.Contains(Names.Key(x)));
            }
        }
    }
}
