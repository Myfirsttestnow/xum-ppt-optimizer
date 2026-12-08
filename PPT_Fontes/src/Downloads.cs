using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace PptFontes
{
    public sealed class Downloads
    {
        readonly IFontHttp http;
        readonly Catalog catalog;
        public Downloads(IFontHttp client, Catalog source) { http = client; catalog = source; }
        public static string NewFolder(string parent, string presentation)
        {
            string name = "PPT_Fontes_" + Names.FileName(Path.GetFileNameWithoutExtension(presentation)) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string path = Path.Combine(parent, name);
            if (Directory.Exists(path)) path += "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
            Directory.CreateDirectory(path); return path;
        }
        public void Download(FontReport report, IEnumerable<FontUse> selected, string folder, CancellationToken cancel, Action<string> progress)
        {
            Directory.CreateDirectory(folder);
            var manifest = new List<object>();
            try
            {
                foreach (var f in selected.Where(x => x.Found).ToList())
                {
                    cancel.ThrowIfCancellationRequested(); progress("Preparando " + f.Name + "…");
                    f.DownloadedFiles.Clear();
                    List<FontAsset> assets = null; string actualSource = "Google Fonts";
                    var errors = new List<string>();
                    if (f.GoogleId != null)
                    {
                        try { assets = catalog.GoogleAssets(f, cancel); }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex) { errors.Add("Google Fonts: " + ex.Message); }
                    }
                    if (assets == null && f.FontsourceId != null)
                    {
                        try { assets = catalog.FontsourceAssets(f, cancel); actualSource = "Fontsource"; }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex) { errors.Add("Fontsource: " + ex.Message); }
                    }
                    if (assets == null && f.FontshareId != null)
                    {
                        try { assets = catalog.FontshareAssets(f, cancel); actualSource = "Fontshare"; }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex) { errors.Add("Fontshare: " + ex.Message); }
                    }
                    if (assets == null)
                    {
                        f.Status = "Falha ao preparar download"; f.Detail = string.Join("\r\n", errors); continue;
                    }
                    string fontFolder = Path.Combine(folder, "fonte-" + Names.FileName(f.Name));
                    Directory.CreateDirectory(fontFolder);
                    int fontFiles = 0, failed = 0;
                    foreach (var asset in assets)
                    {
                        cancel.ThrowIfCancellationRequested(); progress("Baixando " + f.Name + " • " + asset.Name);
                        try
                        {
                            var bytes = asset.Content ?? http.Get(asset.Url, cancel);
                            if (!asset.IsLicense) ValidateFont(bytes);
                            string filename = Names.FileName(asset.Name);
                            string target = Path.Combine(fontFolder, filename);
                            int suffix = 1;
                            while (File.Exists(target)) target = Path.Combine(fontFolder, Path.GetFileNameWithoutExtension(filename) + "_" + (suffix++) + Path.GetExtension(filename));
                            using (var file = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None)) file.Write(bytes, 0, bytes.Length);
                            f.DownloadedFiles.Add(target);
                            if (!asset.IsLicense) fontFiles++;
                            string sha; using (var hash = SHA256.Create()) sha = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                            manifest.Add(new { RequestedFont = f.Name, Family = f.MatchedFamily, Source = actualSource, Url = asset.Url, ArchiveEntry = asset.ArchiveEntry, File = Path.GetFileName(fontFolder) + "/" + Path.GetFileName(target), Bytes = bytes.Length, Sha256 = sha, Subset = asset.Subset, LicenseFile = asset.IsLicense });
                        }
                        catch (OperationCanceledException) { f.Status = "Download cancelado"; f.Detail = "Os arquivos já concluídos foram preservados. Baixe novamente para completar a família."; throw; }
                        catch (Exception ex) { failed++; errors.Add(asset.Name + ": " + ex.Message); }
                    }
                    bool lacksLicense = !assets.Any(x => x.IsLicense);
                    f.Status = fontFiles == 0 ? "Falha no download" : failed > 0 ? "Baixada parcialmente" : "Baixada";
                    f.Detail = fontFiles + " arquivo(s) de fonte salvos; " + failed + " falha(s). Origem: " + actualSource + ". " + string.Join(" | ", errors);
                    if (lacksLicense) f.Detail += " Consulte a licença na página da família; o catálogo não entregou o arquivo de licença neste download.";
                    if (actualSource == "Fontsource") f.Detail += " Os arquivos do Fontsource podem ser separados por alfabeto (subset). Confira a cobertura dos caracteres antes de instalar.";
                    if (assets.Any(x => x.Name.Contains("["))) f.Detail += " Inclui fonte variável: confira pesos e estilos no PowerPoint após instalar.";
                    File.WriteAllText(Path.Combine(fontFolder, "ORIGEM.txt"), f.Name + "\r\nFamília: " + f.MatchedFamily + "\r\n" + f.MatchNote + "\r\n" + f.Detail + "\r\n\r\n" + string.Join("\r\n", assets.Select(x => x.Url)), new UTF8Encoding(true));
                    Reports.Save(report, folder);
                }
            }
            finally
            {
                Reports.SaveJson(Path.Combine(folder, "manifesto-downloads.json"), manifest);
                Reports.Save(report, folder);
            }
        }
        public static void ValidateFont(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 28) throw new InvalidDataException("O arquivo baixado não é uma fonte TTF/OTF válida.");
            string tag = Encoding.ASCII.GetString(bytes, 0, 4);
            if (!(bytes[0] == 0 && bytes[1] == 1 && bytes[2] == 0 && bytes[3] == 0) && tag != "OTTO" && tag != "true")
                throw new InvalidDataException("O servidor não entregou um TTF/OTF instalável (pode ser página de erro ou fonte web).");
            int count = (bytes[4] << 8) | bytes[5];
            if (count < 1 || count > 256 || 12 + count * 16 > bytes.Length) throw new InvalidDataException("Diretório de tabelas da fonte inválido.");
            bool name = false, cmap = false;
            for (int i = 0; i < count; i++)
            {
                int pos = 12 + 16 * i;
                ulong offset = U32(bytes, pos + 8), length = U32(bytes, pos + 12);
                if (offset + length > (ulong)bytes.Length) throw new InvalidDataException("Fonte incompleta: tabela fora dos limites do arquivo.");
                string table = Encoding.ASCII.GetString(bytes, pos, 4); name |= table == "name"; cmap |= table == "cmap";
            }
            if (!name || !cmap) throw new InvalidDataException("A fonte não contém as tabelas de nomes e caracteres esperadas.");
        }
        static uint U32(byte[] b, int p) { return ((uint)b[p] << 24) | ((uint)b[p + 1] << 16) | ((uint)b[p + 2] << 8) | b[p + 3]; }
    }
}
