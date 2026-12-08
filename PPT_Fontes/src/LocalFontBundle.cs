using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace PptFontes
{
    public sealed class LocalFontFile
    {
        public string Path { get; set; }
        public List<string> Names { get; set; }
        public List<string> Notices { get; set; }
        public bool AdobeManaged { get; set; }
        public LocalFontFile() { Names = new List<string>(); Notices = new List<string>(); }
    }
    public sealed class LocalFontInventory
    {
        public List<LocalFontFile> Files = new List<LocalFontFile>();
        public List<string> Warnings = new List<string>();
        readonly Dictionary<string, LocalFontFile> byPath = new Dictionary<string, LocalFontFile>(StringComparer.OrdinalIgnoreCase);
        public static bool IsAdobeManaged(string path)
        {
            string p = (path ?? "").Replace('/', '\\').ToLowerInvariant();
            return p.Contains(@"\coresync\plugins\livetype\") || p.Contains(@"\adobe\adobe fonts\") || p.Contains(@"\creative cloud\fonts\");
        }
        public static LocalFontInventory Discover(CancellationToken cancel, Action<string> progress)
        {
            var inventory = new LocalFontInventory();
            string system = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            string user = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
            var registrations = new List<Tuple<string, string>>();
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                    using (var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts"))
                    {
                        if (key == null) continue;
                        foreach (string display in key.GetValueNames())
                        {
                            string file = key.GetValue(display) as string; if (string.IsNullOrWhiteSpace(file)) continue;
                            file = Environment.ExpandEnvironmentVariables(file.Trim('"'));
                            if (!System.IO.Path.IsPathRooted(file))
                            {
                                string userFile = System.IO.Path.Combine(user, file), systemFile = System.IO.Path.Combine(system, file);
                                file = hive == Registry.CurrentUser && File.Exists(userFile) ? userFile : systemFile;
                            }
                            registrations.Add(Tuple.Create(file, Regex.Replace(display, @"\s*\((?:TrueType|OpenType)\)\s*$", "", RegexOptions.IgnoreCase)));
                        }
                    }
                }
                catch (System.Security.SecurityException ex) { inventory.Warnings.Add("Registro de fontes: " + ex.Message); }
                catch (UnauthorizedAccessException ex) { inventory.Warnings.Add("Registro de fontes: " + ex.Message); }
            }
            foreach (string directory in new[] { system, user }.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                cancel.ThrowIfCancellationRequested();
                if (!Directory.Exists(directory)) continue;
                try
                {
                    foreach (string path in Directory.GetFiles(directory))
                    {
                        if (!Supported(path)) continue;
                        cancel.ThrowIfCancellationRequested(); progress("Lendo fontes instaladas: " + System.IO.Path.GetFileName(path));
                        inventory.Add(path, null);
                    }
                }
                catch (UnauthorizedAccessException ex) { inventory.Warnings.Add("Pasta de fontes: " + ex.Message); }
            }
            foreach (var registration in registrations)
            {
                cancel.ThrowIfCancellationRequested(); inventory.Add(registration.Item1, registration.Item2);
            }
            return inventory;
        }
        public void Add(string path, string registeredName)
        {
            try { path = System.IO.Path.GetFullPath(path); }
            catch (ArgumentException) { Warnings.Add("Um registro de fonte contém um caminho inválido e foi ignorado."); return; }
            LocalFontFile font;
            if (byPath.TryGetValue(path, out font))
            {
                if (!string.IsNullOrWhiteSpace(registeredName) && !font.Names.Contains(registeredName)) font.Names.Add(registeredName);
                return;
            }
            if (IsAdobeManaged(path))
            {
                // Identify registered names without reading the Creative Cloud font cache.
                font = new LocalFontFile { Path = path, AdobeManaged = true };
                if (!string.IsNullOrWhiteSpace(registeredName)) font.Names.Add(registeredName);
                Files.Add(font); byPath[path] = font; return;
            }
            if (!Supported(path) || !File.Exists(path)) return;
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                {
                    if (Warnings.Count < 30) Warnings.Add("Atalho de fonte não exportado: " + System.IO.Path.GetFileName(path));
                    return;
                }
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) font = ReadMetadata(stream);
                font.Path = path;
                if (!string.IsNullOrWhiteSpace(registeredName) && !font.Names.Contains(registeredName)) font.Names.Add(registeredName);
                byPath[path] = font; Files.Add(font);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)) throw;
                if (Warnings.Count < 30) Warnings.Add("Não foi possível ler " + System.IO.Path.GetFileName(path) + ": " + ex.Message);
            }
        }
        public List<LocalFontFile> Find(string name)
        {
            foreach (string candidate in Names.FamilyCandidates(name))
            {
                string key = Names.Key(candidate);
                var matches = Files.Where(x => x.Names.Any(n => Names.Key(n) == key)).ToList();
                if (matches.Count > 0) return matches;
            }
            return new List<LocalFontFile>();
        }
        static bool Supported(string path) { return new[] { ".ttf", ".otf", ".ttc", ".otc" }.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant()); }
        static ushort U16(byte[] data, int offset) { return (ushort)((data[offset] << 8) | data[offset + 1]); }
        static uint U32(byte[] data, int offset) { return ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3]; }
        static byte[] Read(Stream stream, long offset, int count)
        {
            if (offset < 0 || count < 0 || offset > stream.Length || count > stream.Length - offset) throw new InvalidDataException("Tabela de nomes fora dos limites da fonte.");
            stream.Position = offset; var result = new byte[count]; int position = 0, read;
            while (position < count && (read = stream.Read(result, position, count - position)) > 0) position += read;
            if (position != count) throw new InvalidDataException("Arquivo de fonte incompleto.");
            return result;
        }
        public static LocalFontFile ReadMetadata(Stream stream)
        {
            var result = new LocalFontFile();
            var header = Read(stream, 0, 12); var offsets = new List<long>();
            if (Encoding.ASCII.GetString(header, 0, 4) == "ttcf")
            {
                uint count = U32(header, 8);
                if (count < 1 || count > 256) throw new InvalidDataException("Coleção de fontes inválida.");
                var directory = Read(stream, 12, checked((int)count * 4));
                for (int i = 0; i < count; i++) offsets.Add(U32(directory, i * 4));
            }
            else offsets.Add(0);
            foreach (long offset in offsets)
            {
                var sfnt = Read(stream, offset, 12); string tag = Encoding.ASCII.GetString(sfnt, 0, 4);
                if (U32(sfnt, 0) != 0x00010000 && tag != "OTTO" && tag != "true") throw new InvalidDataException("Formato de fonte não suportado.");
                int tables = U16(sfnt, 4);
                if (tables < 1 || tables > 256) throw new InvalidDataException("Diretório de tabelas inválido.");
                var directory = Read(stream, offset + 12, tables * 16);
                for (int i = 0; i < tables; i++)
                {
                    int p = i * 16;
                    long start = U32(directory, p + 8), length = U32(directory, p + 12);
                    if (start + length > stream.Length) throw new InvalidDataException("Tabela de fonte incompleta.");
                    if (Encoding.ASCII.GetString(directory, p, 4) != "name") continue;
                    if (length < 6 || length > 4 * 1024 * 1024) throw new InvalidDataException("Tabela de nomes inválida.");
                    ParseNames(Read(stream, start, (int)length), result);
                }
            }
            if (result.Names.Count == 0) throw new InvalidDataException("Fonte sem nomes identificáveis.");
            result.Names = result.Names.Distinct().ToList(); result.Notices = result.Notices.Distinct().ToList();
            return result;
        }
        static void ParseNames(byte[] data, LocalFontFile output)
        {
            int count = U16(data, 2), storage = U16(data, 4);
            if (count > 8000 || 6 + count * 12 > data.Length || storage > data.Length) throw new InvalidDataException("Registros de nome inválidos.");
            var groups = new Dictionary<string, Dictionary<int, string>>();
            for (int i = 0; i < count; i++)
            {
                int r = 6 + i * 12, platform = U16(data, r), encoding = U16(data, r + 2), language = U16(data, r + 4), id = U16(data, r + 6);
                int length = U16(data, r + 8), start = storage + U16(data, r + 10);
                if (start + length > data.Length) throw new InvalidDataException("Nome de fonte fora dos limites.");
                string value;
                if (platform == 0 || platform == 3)
                {
                    if (length % 2 != 0) continue;
                    value = Encoding.BigEndianUnicode.GetString(data, start, length);
                }
                else if (platform == 1 && encoding == 0) value = Encoding.GetEncoding(10000).GetString(data, start, length);
                else continue;
                value = value.Trim('\0', ' ', '\r', '\n');
                if (value.Length == 0) continue;
                if (new[] { 1, 4, 6, 16, 21 }.Contains(id)) output.Names.Add(value);
                if (id == 0 || id == 13 || id == 14) if (output.Notices.Count < 24 && value.Length < 12000) output.Notices.Add(value);
                string group = platform + ":" + encoding + ":" + language;
                Dictionary<int, string> records;
                if (!groups.TryGetValue(group, out records)) groups[group] = records = new Dictionary<int, string>();
                records[id] = value;
            }
            foreach (var group in groups.Values)
                foreach (int familyId in new[] { 1, 16, 21 })
                {
                    int styleId = familyId == 1 ? 2 : familyId == 16 ? 17 : 22;
                    string family, style;
                    if (group.TryGetValue(familyId, out family) && group.TryGetValue(styleId, out style)) output.Names.Add(family + " " + style);
                }
        }
    }
    public sealed class LocalPackageItem
    {
        public string Font { get; set; }
        public string Usage { get; set; }
        public string Status { get; set; }
        public string Note { get; set; }
        public string AdobeSearchUrl { get; set; }
        public string MicrosoftDownloadUrl { get; set; }
        public List<string> Files { get; set; }
        public LocalPackageItem() { Files = new List<string>(); }
    }
    public sealed class LocalPackageResult
    {
        public string Presentation { get; set; }
        public string ArchivePath { get; set; }
        public int FilesPacked { get; set; }
        public int FontsPacked { get; set; }
        public int FontsPending { get; set; }
        public List<LocalPackageItem> Items { get; set; }
        public List<string> Warnings { get; set; }
        public LocalPackageResult() { Items = new List<LocalPackageItem>(); Warnings = new List<string>(); }
    }
    public static class LocalFontBundle
    {
        public static LocalPackageResult Create(FontReport report, LocalFontInventory inventory, CancellationToken cancel, Action<string> progress)
        {
            cancel.ThrowIfCancellationRequested();
            string presentation = Path.GetFullPath(report.Presentation);
            if (!File.Exists(presentation)) throw new FileNotFoundException("A apresentação não está mais disponível.", presentation);
            var source = new FileInfo(presentation);
            if (report.SourceModifiedTicks != 0 && (source.LastWriteTimeUtc.Ticks != report.SourceModifiedTicks || source.Length != report.SourceBytes))
                throw new IOException("O PPT mudou desde a análise. Escolha o arquivo novamente antes de empacotar as fontes.");
            string directory = Path.GetDirectoryName(presentation);
            string stem = Names.FileName(Path.GetFileNameWithoutExtension(presentation)) + "_Fontes";
            string target = Path.Combine(directory, stem + ".zip"); int version = 2;
            while (File.Exists(target)) target = Path.Combine(directory, stem + "_" + version++ + ".zip");
            string temporary = Path.Combine(directory, ".ppt-fontes-" + Guid.NewGuid().ToString("N") + ".tmp");
            var result = new LocalPackageResult { Presentation = presentation, ArchivePath = target };
            result.Warnings.AddRange(inventory.Warnings);
            result.Warnings.Add("O pacote inclui arquivos locais correspondentes às famílias identificadas no PPT, inclusive referências de temas. Ter a fonte instalada não comprova autorização para redistribuí-la; a licença de cada fonte continua aplicável.");
            result.Warnings.Add("Arquivos gerenciados pelo Adobe Fonts não são exportados. Ative as famílias nas máquinas de destino com acesso válido ao Creative Cloud, ou use uma licença desktop apropriada.");
            var copied = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var manifest = new List<object>(); long bytesTotal = 0;
            bool completed = false;
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
                {
                    foreach (var font in report.Fonts)
                    {
                        cancel.ThrowIfCancellationRequested(); progress("Reunindo fontes locais: " + font.Name);
                        var item = new LocalPackageItem { Font = font.Name, Usage = font.Usage, AdobeSearchUrl = font.AdobeSearchUrl, MicrosoftDownloadUrl = font.MicrosoftDownloadUrl };
                        var candidates = inventory.Find(font.Name);
                        bool managed = candidates.Any(x => x.AdobeManaged || LocalFontInventory.IsAdobeManaged(x.Path));
                        var errors = new List<string>();
                        foreach (var local in candidates)
                        {
                            cancel.ThrowIfCancellationRequested();
                            if (local.AdobeManaged || LocalFontInventory.IsAdobeManaged(local.Path)) continue;
                            string prior;
                            if (copied.TryGetValue(local.Path, out prior)) { item.Files.Add(prior); continue; }
                            byte[] bytes;
                            try
                            {
                                var info = new FileInfo(local.Path);
                                long length = info.Length, modified = info.LastWriteTimeUtc.Ticks;
                                if (length > 128 * 1024 * 1024 || bytesTotal + length > 1024L * 1024 * 1024) throw new IOException("Limite de tamanho excedido (128 MB por fonte / 1 GB total).");
                                bytes = ReadFont(local.Path, cancel);
                                using (var verify = new MemoryStream(bytes, false)) LocalFontInventory.ReadMetadata(verify);
                                info.Refresh();
                                if (info.Length != length || info.LastWriteTimeUtc.Ticks != modified) throw new IOException("A fonte mudou durante a leitura. Tente empacotar novamente.");
                            }
                            catch (OperationCanceledException) { throw; }
                            catch (Exception ex)
                            {
                                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)) throw;
                                errors.Add(Path.GetFileName(local.Path) + ": " + ex.Message); continue;
                            }
                            // Archive write failures abort the whole transaction, so no damaged font entry is delivered.
                            string entryName = "Fontes/" + (result.FilesPacked + 1).ToString("D3") + "-" + Names.FileName(Path.GetFileName(local.Path));
                            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                            using (var output = entry.Open()) output.Write(bytes, 0, bytes.Length);
                            string hash;
                            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                            manifest.Add(new { File = entryName, Source = local.Path, Sha256 = hash, Bytes = bytes.Length, Names = local.Names, Notices = local.Notices, Collection = new[] { ".ttc", ".otc" }.Contains(Path.GetExtension(local.Path).ToLowerInvariant()) });
                            copied[local.Path] = entryName; item.Files.Add(entryName); result.FilesPacked++; bytesTotal += bytes.Length;
                        }
                        item.Status = item.Files.Count > 0 ? errors.Count > 0 || managed ? "Incluída parcialmente" : "Incluída" : managed ? "Adobe Fonts — ativar no destino" : "Arquivo local não localizado";
                        item.Note = string.Join(" | ", errors);
                        if (managed) item.Note += " Arquivos gerenciados pelo Creative Cloud foram excluídos do ZIP.";
                        if (candidates.Count == 0 && font.Installed) item.Note += " A fonte aparece instalada, mas seu arquivo não foi encontrado nas pastas e registros de fontes do Windows; pode depender de um serviço de ativação.";
                        if (font.Embedded) item.Note += " A versão incorporada no PPT não é extraída; o ZIP utiliza somente arquivos locais identificados.";
                        result.Items.Add(item);
                    }
                    result.FontsPacked = result.Items.Count(x => x.Files.Count > 0);
                    result.FontsPending = result.Items.Count(x => x.Status != "Incluída");
                    Write(archive, "relatorio-pacote.json", Reports.Json().Serialize(result));
                    Write(archive, "manifesto-arquivos.json", Reports.Json().Serialize(manifest));
                    Write(archive, "analise-ppt.json", Reports.Json().Serialize(report));
                    var readme = new StringBuilder("PPT FONTES 1.4 - FONTES LOCAIS\r\nApresentação: " + Path.GetFileName(presentation) + "\r\n" + result.FilesPacked + " arquivo(s); " + result.FontsPacked + " família(s)/referência(s) incluída(s); " + result.FontsPending + " pendência(s).\r\n\r\n");
                    foreach (var item in result.Items) readme.AppendLine(item.Font + " | " + item.Usage + " | " + item.Status + "\r\n" + item.Note + "\r\nArquivos: " + string.Join(", ", item.Files) + "\r\nAdobe (consulta manual): " + item.AdobeSearchUrl + "\r\n" + (item.MicrosoftDownloadUrl == null ? "" : "Microsoft (download oficial para instalar no destino): " + item.MicrosoftDownloadUrl + "\r\n") + "\r\n");
                    readme.AppendLine("AVISOS\r\n" + string.Join("\r\n", result.Warnings));
                    Write(archive, "LEIA-ME.txt", readme.ToString());
                    Write(archive, "COMO-INSTALAR.txt", "Extraia o ZIP. Abra a pasta Fontes, selecione os arquivos TTF/OTF/TTC/OTC e use o comando Instalar do Windows. O suporte a cada formato depende do sistema de destino. Reabra o PowerPoint.\r\n\r\nConsulte LEIA-ME.txt para fontes ausentes, parciais ou gerenciadas pela Adobe. O pacote não altera o PPT nem instala fontes automaticamente.\r\nColeções TTC/OTC são preservadas inteiras e podem conter famílias adicionais. Todas as variantes locais identificadas de cada família são incluídas, não apenas o peso utilizado no slide.\r\n");
                }
                cancel.ThrowIfCancellationRequested();
                File.Move(temporary, target); completed = true; return result;
            }
            finally { if (!completed && File.Exists(temporary)) File.Delete(temporary); }
        }
        static byte[] ReadFont(string path, CancellationToken cancel)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var output = new MemoryStream())
            {
                var buffer = new byte[65536]; int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (output.Length + read > 128 * 1024 * 1024) throw new IOException("A fonte excede 128 MB.");
                    output.Write(buffer, 0, read);
                }
                return output.ToArray();
            }
        }
        static void Write(ZipArchive archive, string name, string text)
        {
            using (var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(true))) writer.Write(text);
        }
    }
}
