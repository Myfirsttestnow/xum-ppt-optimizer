using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace PptFontes
{
    public interface IFontHttp
    {
        byte[] Get(string url, CancellationToken cancel);
    }
    public sealed class FontHttp : IFontHttp
    {
        public static void ValidateUrl(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
                !new[] { "api.github.com", "raw.githubusercontent.com", "api.fontsource.org", "cdn.jsdelivr.net", "fonts.gstatic.com", "api.fontshare.com", "cdn.fontshare.com" }.Contains(uri.Host.ToLowerInvariant()))
                throw new InvalidDataException("Endereço de download fora dos catálogos permitidos: " + url);
        }
        public byte[] Get(string url, CancellationToken cancel)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            for (int redirect = 0; redirect < 5; redirect++)
            {
                ValidateUrl(url); cancel.ThrowIfCancellationRequested();
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "PPT-Fontes/1.4 (Windows desktop; public font catalogs)";
                request.Accept = "application/json, application/octet-stream, text/plain, */*";
                request.Timeout = 30000; request.ReadWriteTimeout = 30000; request.AllowAutoRedirect = false;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (cancel.Register(request.Abort))
                {
                    try
                    {
                        using (var response = (HttpWebResponse)request.GetResponse())
                        {
                            int status = (int)response.StatusCode;
                            if (status >= 300 && status < 400)
                            {
                                url = new Uri(new Uri(url), response.Headers["Location"]).AbsoluteUri; continue;
                            }
                            if (response.ContentLength > 40 * 1024 * 1024) throw new InvalidDataException("O download excede 40 MB por arquivo.");
                            using (var stream = response.GetResponseStream())
                            using (var output = new MemoryStream())
                            {
                                var buffer = new byte[65536]; int n;
                                while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                                {
                                    cancel.ThrowIfCancellationRequested();
                                    if (output.Length + n > 40 * 1024 * 1024) throw new InvalidDataException("O download excede 40 MB por arquivo.");
                                    output.Write(buffer, 0, n);
                                }
                                return output.ToArray();
                            }
                        }
                    }
                    catch (WebException) { cancel.ThrowIfCancellationRequested(); throw; }
                }
            }
            throw new InvalidDataException("Redirecionamentos demais no download.");
        }
    }
    public sealed class Catalog
    {
        public const string GoogleTreeUrl = "https://api.github.com/repos/google/fonts/git/trees/main?recursive=1";
        public const string FontsourceListUrl = "https://api.fontsource.org/fontlist?family";
        public const string FontshareListUrl = "https://api.fontshare.com/v2/fonts";
        readonly IFontHttp http;
        readonly string cache;
        public Dictionary<string, List<string>> GooglePaths = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> FontsourceFamilies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> FontshareFamilies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public bool GoogleAvailable, FontsourceAvailable, FontshareAvailable;
        public bool Complete { get { return GoogleAvailable && FontsourceAvailable && FontshareAvailable; } }
        public List<string> Warnings = new List<string>();
        public Catalog(IFontHttp client, string cacheDirectory) { http = client; cache = cacheDirectory; }
        public void Load(CancellationToken cancel, Action<string> progress, bool force)
        {
            Warnings.Clear(); GoogleAvailable = FontsourceAvailable = FontshareAvailable = false;
            GooglePaths.Clear(); FontsourceFamilies.Clear(); FontshareFamilies.Clear();
            progress("Consultando catálogo do Google Fonts…");
            try
            {
                ReadCatalog(GoogleTreeUrl, "google-tree.json", cancel, force, ParseGoogle); GoogleAvailable = true;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { Warnings.Add("Google Fonts indisponível: " + ex.Message); }
            cancel.ThrowIfCancellationRequested(); progress("Consultando catálogo do Fontsource…");
            try
            {
                ReadCatalog(FontsourceListUrl, "fontsource-list.json", cancel, force, ParseFontsource); FontsourceAvailable = true;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { Warnings.Add("Fontsource indisponível: " + ex.Message); }
            cancel.ThrowIfCancellationRequested(); progress("Consultando catálogo do Fontshare…");
            try
            {
                ReadCatalog(FontshareListUrl, "fontshare-list.json", cancel, force, ParseFontshare); FontshareAvailable = true;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { Warnings.Add("Fontshare indisponível: " + ex.Message); }
        }
        void ReadCatalog(string url, string file, CancellationToken cancel, bool force, Action<string> parse)
        {
            string path = cache == null ? null : Path.Combine(cache, file);
            if (!force && path != null && File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < TimeSpan.FromHours(24))
            {
                parse(File.ReadAllText(path, Encoding.UTF8)); return;
            }
            var text = Encoding.UTF8.GetString(http.Get(url, cancel));
            // Check the full provider schema before persisting, not only JSON syntax.
            parse(text);
            if (path != null)
            {
                try { Directory.CreateDirectory(cache); File.WriteAllText(path, text, new UTF8Encoding(false)); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        public string Summary
        {
            get { return "Google Fonts: " + (GoogleAvailable ? "OK (" + GooglePaths.Count + ")" : "falhou") + "   |   Fontsource: " + (FontsourceAvailable ? "OK (" + FontsourceFamilies.Count + ")" : "falhou") + "   |   Fontshare: " + (FontshareAvailable ? "OK (" + FontshareFamilies.Count + ")" : "falhou"); }
        }
        public string Diagnostics
        {
            get { return Summary + "\r\n\r\n" + (Warnings.Count == 0 ? "Os três catálogos de download foram lidos. Adobe Fonts é uma consulta manual com sua conta." : string.Join("\r\n\r\n", Warnings)) + "\r\n\r\nAs fontes instaladas no PC e o botão de ZIP local independem destas consultas online."; }
        }
        public void ParseGoogle(string json)
        {
            var root = Obj(Reports.Json().DeserializeObject(json));
            if (root.ContainsKey("truncated") && Convert.ToBoolean(root["truncated"])) throw new InvalidDataException("O catálogo do Google veio incompleto. A consulta não será tratada como ausência da fonte.");
            foreach (var node in Array(root, "tree"))
            {
                var item = Obj(node); string path = Str(item, "path");
                if (Str(item, "type") != "blob" || !Regex.IsMatch(path, @"^(ofl|apache|ufl|cc-by-sa)/[^/]+/", RegexOptions.IgnoreCase)) continue;
                if (!Regex.IsMatch(path, @"\.(ttf|otf)$|/(OFL\.txt|LICENSE(?:\.txt)?|UFL\.txt|METADATA\.pb)$", RegexOptions.IgnoreCase)) continue;
                string key = path.Split('/')[1]; List<string> paths;
                if (!GooglePaths.TryGetValue(Names.Key(key), out paths)) GooglePaths[Names.Key(key)] = paths = new List<string>();
                paths.Add(path);
            }
            if (GooglePaths.Count == 0) throw new InvalidDataException("Catálogo do Google Fonts vazio ou em formato inesperado.");
        }
        public void ParseFontsource(string json)
        {
            var root = Obj(Reports.Json().DeserializeObject(json));
            foreach (var kv in root)
            {
                var family = kv.Value as string;
                if (!string.IsNullOrWhiteSpace(family)) FontsourceFamilies[kv.Key] = family;
            }
            if (FontsourceFamilies.Count == 0) throw new InvalidDataException("Catálogo do Fontsource vazio ou em formato inesperado.");
        }
        public void Resolve(FontReport report, CancellationToken cancel)
        {
            report.Warnings.RemoveAll(x => x.StartsWith("Google Fonts indisponível:") || x.StartsWith("Fontsource indisponível:") || x.StartsWith("Fontshare indisponível:"));
            foreach (var f in report.Fonts)
            {
                cancel.ThrowIfCancellationRequested(); ResolveOne(f);
            }
            foreach (var w in Warnings) if (!report.Warnings.Contains(w)) report.Warnings.Add(w);
        }
        public void ResolveOne(FontUse f)
        {
            f.GoogleId = f.FontsourceId = f.FontshareId = f.MatchedFamily = f.MatchNote = null;
            foreach (var candidate in Names.FamilyCandidates(f.Name))
            {
                string key = Names.Key(candidate);
                bool google = GoogleAvailable && GooglePaths.ContainsKey(key);
                var fs = FontsourceAvailable ? FontsourceFamilies.FirstOrDefault(x => Names.Key(x.Value) == key) : default(KeyValuePair<string, string>);
                var share = FontshareAvailable ? FontshareFamilies.FirstOrDefault(x => Names.Key(x.Value) == key) : default(KeyValuePair<string, string>);
                if (!google && fs.Key == null && share.Key == null) continue;
                f.GoogleId = google ? key : null; f.FontsourceId = fs.Key; f.FontshareId = share.Key;
                f.MatchedFamily = fs.Value ?? share.Value ?? candidate;
                if (Names.Key(f.Name) != key) f.MatchNote = "Nome com estilo: família associada a '" + f.MatchedFamily + "'. Os arquivos mantêm os nomes originais; confira essa variante no PowerPoint.";
                break;
            }
            if (f.Found)
            {
                f.Status = f.Installed ? "Disponível • já instalada" : "Disponível para baixar";
                f.Detail = "Família localizada por nome; o download verifica os arquivos TTF/OTF disponíveis.";
                if (f.Embedded) f.Detail += " Há também uma fonte incorporada no PPT; isso não comprova que exista uma instalação no Windows.";
            }
            else if (f.MicrosoftDownloadUrl != null)
            {
                f.Status = f.Installed ? "Instalada • Microsoft" : "Microsoft • download oficial";
                f.Detail = f.MicrosoftStatus;
            }
            else if (!Complete)
            {
                f.Status = f.Installed ? "Instalada • consulta parcial" : "Consulta incompleta";
                f.Detail = "Não foi possível consultar todos os catálogos de download. Tente Atualizar catálogos com acesso à internet. O Adobe Fonts pode ser consultado pelo link próprio, usando sua conta.";
            }
            else
            {
                f.Status = f.Installed ? "Instalada • sem download" : "Não encontrada nos catálogos";
                f.Detail = f.Installed ? "A fonte está instalada neste computador, mas não foi localizada nos catálogos de download." : "Não encontrada no Google Fonts, Fontsource ou Fontshare. Use o link Adobe Fonts para consultar com sua conta, ou solicite a fonte ao autor do PPT. O catálogo Adobe não foi consultado automaticamente.";
                if (f.Embedded) f.Detail += " Há uma referência incorporada no arquivo. O programa não extrai esse formato.";
            }
        }
        public List<FontAsset> GoogleAssets(FontUse font, CancellationToken cancel)
        {
            if (font.GoogleId == null) return new List<FontAsset>();
            var paths = GooglePaths[font.GoogleId];
            var metadataPath = paths.FirstOrDefault(x => x.EndsWith("/METADATA.pb", StringComparison.Ordinal));
            if (metadataPath == null) throw new InvalidDataException("Família sem metadados para confirmar o nome.");
            var metadata = Encoding.UTF8.GetString(http.Get(Raw(metadataPath), cancel));
            var name = Regex.Match(metadata, @"(?m)^name:\s*""([^""]+)""");
            if (!name.Success || !Names.FamilyCandidates(font.Name).Any(x => Names.Key(x) == Names.Key(name.Groups[1].Value)))
                throw new InvalidDataException("O nome interno do Google Fonts não corresponde à fonte solicitada. Confira manualmente.");
            font.MatchedFamily = name.Groups[1].Value;
            // Files listed in METADATA.pb are the published faces. Avoid obsolete or test binaries.
            var published = Regex.Matches(metadata, @"(?m)^\s+filename:\s*""([^""]+)""").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
            string directory = metadataPath.Substring(0, metadataPath.LastIndexOf('/') + 1);
            var result = new List<FontAsset>();
            foreach (var filename in published)
            {
                string path = directory + filename;
                if (!paths.Contains(path) || !Regex.IsMatch(filename, @"^[^/\\]+\.(ttf|otf)$", RegexOptions.IgnoreCase)) continue;
                result.Add(new FontAsset { Name = filename, Url = Raw(path) });
            }
            foreach (string license in paths.Where(x => Regex.IsMatch(x, @"/(OFL\.txt|LICENSE(?:\.txt)?|UFL\.txt)$", RegexOptions.IgnoreCase)))
                result.Add(new FontAsset { Name = Path.GetFileName(license), Url = Raw(license), IsLicense = true });
            if (!result.Any(x => !x.IsLicense)) throw new InvalidDataException("Família encontrada, mas sem arquivo TTF/OTF publicado no catálogo.");
            return result;
        }
        public List<FontAsset> FontsourceAssets(FontUse font, CancellationToken cancel)
        {
            if (font.FontsourceId == null) return new List<FontAsset>();
            var text = Encoding.UTF8.GetString(http.Get("https://api.fontsource.org/v1/fonts/" + Uri.EscapeDataString(font.FontsourceId), cancel));
            return ParseFontsourceAssets(text, font);
        }
        public void ParseFontshare(string json)
        {
            object root = Reports.Json().DeserializeObject(json);
            int total = -1;
            var dictionary = root as Dictionary<string, object>;
            if (dictionary != null)
            {
                object count;
                if (dictionary.TryGetValue("count_total", out count) || dictionary.TryGetValue("total", out count)) int.TryParse(Convert.ToString(count), out total);
                object hasMore;
                if (dictionary.TryGetValue("has_more", out hasMore) && hasMore is bool && (bool)hasMore)
                    throw new InvalidDataException("O Fontshare retornou uma página parcial do catálogo. Atualize os catálogos para tentar novamente.");
                root = FontshareRows(dictionary);
            }
            var rows = root as IEnumerable;
            if (rows == null || root is string || root is Dictionary<string, object>) throw new InvalidDataException("Lista do Fontshare em formato inesperado.");
            var families = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (object item in rows)
            {
                var entry = Obj(item);
                string name = Str(entry, "name"), slug = Str(entry, "slug");
                if (name.Length == 0) name = Str(entry, "family");
                if (name.Length == 0 || !Regex.IsMatch(slug, @"^[A-Za-z0-9]+(?:-[A-Za-z0-9]+)*$")) throw new InvalidDataException("Família do Fontshare sem nome / identificador válido.");
                families[slug] = name;
            }
            if (families.Count == 0 || total > families.Count) throw new InvalidDataException("O catálogo do Fontshare veio vazio ou incompleto.");
            FontshareFamilies = families;
        }
        static object FontshareRows(Dictionary<string, object> root)
        {
            foreach (string key in new[] { "fonts", "data", "results" })
            {
                object value;
                if (!root.TryGetValue(key, out value)) continue;
                var nested = value as Dictionary<string, object>;
                return nested == null ? value : FontshareRows(nested);
            }
            throw new InvalidDataException("O Fontshare não retornou a lista de famílias esperada.");
        }
        public List<FontAsset> FontshareAssets(FontUse font, CancellationToken cancel)
        {
            if (font.FontshareId == null) return new List<FontAsset>();
            string family;
            if (!FontshareFamilies.TryGetValue(font.FontshareId, out family) || !Names.FamilyCandidates(font.Name).Any(x => Names.Key(x) == Names.Key(family)))
                throw new InvalidDataException("A família do Fontshare não corresponde à fonte solicitada.");
            string url = "https://api.fontshare.com/v2/fonts/download/" + Uri.EscapeDataString(font.FontshareId);
            return ParseFontshareZip(http.Get(url, cancel), url, cancel);
        }
        public static List<FontAsset> ParseFontshareZip(byte[] bytes, string url, CancellationToken cancel)
        {
            FontHttp.ValidateUrl(url);
            var result = new List<FontAsset>(); long total = 0;
            using (var stream = new MemoryStream(bytes, false))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                if (archive.Entries.Count > 2500) throw new InvalidDataException("O ZIP de fontes contém arquivos demais.");
                foreach (var entry in archive.Entries)
                {
                    cancel.ThrowIfCancellationRequested();
                    string fullName = entry.FullName.Replace('\\', '/');
                    if (fullName.Split('/').Contains("..") || fullName.StartsWith("/")) throw new InvalidDataException("O ZIP contém um caminho inválido.");
                    if (fullName.StartsWith("__MACOSX/") || Path.GetFileName(fullName).StartsWith("._")) continue;
                    bool font = Regex.IsMatch(fullName, @"\.(ttf|otf)$", RegexOptions.IgnoreCase);
                    bool license = Regex.IsMatch(Path.GetFileName(fullName), @"(?:license|licence|ofl|ffl|eula)[^/]*\.(txt|md|pdf)$", RegexOptions.IgnoreCase);
                    if (!font && !license) continue;
                    if (entry.Length > 40 * 1024 * 1024 || (total += entry.Length) > 150 * 1024 * 1024) throw new InvalidDataException("O ZIP de fontes excede os limites de leitura.");
                    byte[] content;
                    using (var input = entry.Open())
                    using (var output = new MemoryStream())
                    {
                        var buffer = new byte[65536]; int read;
                        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            cancel.ThrowIfCancellationRequested();
                            if (output.Length + read > 40 * 1024 * 1024) throw new InvalidDataException("Arquivo do ZIP excede 40 MB.");
                            output.Write(buffer, 0, read);
                        }
                        content = output.ToArray();
                    }
                    if (font) Downloads.ValidateFont(content);
                    result.Add(new FontAsset { Name = Path.GetFileName(fullName), Url = url, Content = content, ArchiveEntry = fullName, IsLicense = license });
                }
            }
            if (!result.Any(x => !x.IsLicense)) throw new InvalidDataException("O Fontshare não entregou fontes TTF/OTF neste ZIP.");
            return result;
        }
        public static List<FontAsset> ParseFontsourceAssets(string json, FontUse font)
        {
            var root = Obj(Reports.Json().DeserializeObject(json)); string family = Str(root, "family");
            if (!Names.FamilyCandidates(font.Name).Any(x => Names.Key(x) == Names.Key(family))) throw new InvalidDataException("O Fontsource retornou uma família diferente da solicitada.");
            font.MatchedFamily = family;
            object variantsObj;
            if (!root.TryGetValue("variants", out variantsObj)) throw new InvalidDataException("O Fontsource não informou arquivos para download.");
            var result = new List<FontAsset>();
            foreach (var weight in Obj(variantsObj))
                foreach (var style in Obj(weight.Value))
                    foreach (var subset in Obj(style.Value))
                    {
                        object urlsObj;
                        var variant = Obj(subset.Value); if (!variant.TryGetValue("url", out urlsObj)) continue;
                        var urls = Obj(urlsObj);
                        foreach (string ext in new[] { "ttf", "otf" })
                        {
                            string url = Str(urls, ext); if (url.Length == 0) continue;
                            FontHttp.ValidateUrl(url);
                            result.Add(new FontAsset { Name = Names.FileName(font.FontsourceId + "-" + subset.Key + "-" + weight.Key + "-" + style.Key) + "." + ext, Url = url, Subset = subset.Key });
                            break;
                        }
                    }
            if (result.Count == 0) throw new InvalidDataException("A família está no Fontsource, mas não há TTF/OTF disponível. Arquivos WOFF/WOFF2 não são instalados como fonte do Windows.");
            return result.GroupBy(x => x.Url).Select(x => x.First()).ToList();
        }
        static string Raw(string path) { return "https://raw.githubusercontent.com/google/fonts/main/" + string.Join("/", path.Split('/').Select(Uri.EscapeDataString)); }
        public static Dictionary<string, object> Obj(object value)
        {
            var result = value as Dictionary<string, object>;
            if (result == null) throw new InvalidDataException("Resposta de catálogo em formato inesperado.");
            return result;
        }
        public static IEnumerable<object> Array(Dictionary<string, object> root, string key)
        {
            object value; if (!root.TryGetValue(key, out value)) throw new InvalidDataException("Campo ausente no catálogo: " + key);
            var array = value as IEnumerable; if (array == null) throw new InvalidDataException("Lista de catálogo inválida: " + key);
            return array.Cast<object>();
        }
        public static string Str(Dictionary<string, object> root, string key) { object value; return root.TryGetValue(key, out value) ? value as string ?? "" : ""; }
    }
}
