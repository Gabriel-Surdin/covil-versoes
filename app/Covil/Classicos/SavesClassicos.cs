// Saves dos clássicos: ficam na pasta da pessoa (Saves\<console>), que costuma estar na nuvem. Antes de jogar vem o mais
// novo; depois de jogar o novo sobe e uma cópia fica em _versoes. O que seria trocado é sempre guardado antes.
using System.Text.RegularExpressions;

namespace Covil.Classicos;

static class SavesClassicos
{
    static readonly object um = new();
    static Dictionary<string, FileInfo> Ver(string pasta)
    {
        var d = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase); if (!Directory.Exists(pasta)) return d; int n = pasta.TrimEnd('\\').Length + 1;
        foreach (var f in new DirectoryInfo(pasta).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })) { string r = f.FullName[n..]; if (!r.StartsWith("_versoes", StringComparison.OrdinalIgnoreCase) && f.Name != "desktop.ini") d[r] = f; }
        return d;
    }
    static bool Iguais(FileInfo a, FileInfo b) { if (a.Length != b.Length) return false; if (a.Length > 64 << 20) return Math.Abs((a.LastWriteTimeUtc - b.LastWriteTimeUtc).TotalSeconds) < 3; try { return File.ReadAllBytes(a.FullName).AsSpan().SequenceEqual(File.ReadAllBytes(b.FullName)); } catch { return false; } }
    static void Copiar(string de, string para, bool agora = false) { Directory.CreateDirectory(Path.GetDirectoryName(para)); string t = para + ".covil-tmp"; File.Copy(de, t, true); File.Move(t, para, true); if (agora) File.SetLastWriteTimeUtc(para, DateTime.UtcNow); }
    static string Nova(string nuvem, string fim) { string v = Path.Combine(nuvem, "_versoes", DateTime.Now.ToString("yyyyMMdd-HHmmss")); for (int i = 0; Directory.Exists(v + "-" + fim); i++) v = Path.Combine(nuvem, "_versoes", DateTime.Now.AddSeconds(i + 1).ToString("yyyyMMdd-HHmmss")); return v + "-" + fim; }

    // Já existe uma cópia igual entre as últimas versões?
    static bool Guardado(string nuvem, string r, FileInfo f) { string v = Path.Combine(nuvem, "_versoes"); return Directory.Exists(v) && new DirectoryInfo(v).GetDirectories().OrderByDescending(d => d.Name).Take(12).Any(d => new FileInfo(Path.Combine(d.FullName, r)) is { Exists: true } x && Iguais(x, f)); }

    // Vale o arquivo mais novo de cada lado. Devolve se algo subiu para a nuvem.
    public static bool Sincronizar(string local, string nuvem, bool porArquivo)
    {
        lock (um)
        {
            var a = Ver(local); var b = Ver(nuvem); var sobe = new List<string>(); string antes = "";
            foreach (var r in a.Keys.Union(b.Keys, StringComparer.OrdinalIgnoreCase).ToList())
            {
                a.TryGetValue(r, out var l); b.TryGetValue(r, out var n); if (l != null && n != null && Iguais(l, n)) continue; bool subir = n == null || l != null && l.LastWriteTimeUtc > n.LastWriteTimeUtc; var perde = subir ? n : l;
                if (perde != null && !Guardado(nuvem, r, perde)) { if (antes == "") antes = Nova(nuvem, "antes"); Copiar(perde.FullName, Path.Combine(antes, r)); } // o que vai ser trocado
                if (subir) { Copiar(l.FullName, Path.Combine(nuvem, r)); sobe.Add(r); } else Copiar(n.FullName, Path.Combine(local, r));
            }
            if (sobe.Count == 0) return false;
            string v = Nova(nuvem, "covil"); foreach (var r in porArquivo ? sobe : Ver(local).Keys.ToList()) Copiar(Path.Combine(local, r), Path.Combine(v, r)); Podar(nuvem); return true;
        }
    }
    // Só as cópias que este programa fez: as antigas da pessoa ficam
    static void Podar(string nuvem) { foreach (var v in new DirectoryInfo(Path.Combine(nuvem, "_versoes")).GetDirectories().Where(d => Regex.IsMatch(d.Name, @"^\d{8}-\d{6}-(covil|antes)$")).OrderByDescending(d => d.Name).Skip(60)) try { v.Delete(true); } catch { } }

    public sealed record Versao(string Arquivo, DateTime Quando, bool Seguranca, long Tamanho);
    static bool DoJogo(string r, string jogo) => jogo == "" || Path.GetFileName(r).StartsWith(jogo + ".", StringComparison.OrdinalIgnoreCase);
    public static List<Versao> Versoes(string nuvem, string jogo)
    {
        var l = new List<Versao>(); string p = Path.Combine(nuvem, "_versoes"); if (!Directory.Exists(p)) return l;
        foreach (var d in new DirectoryInfo(p).GetDirectories().OrderByDescending(d => d.Name)) { var m = Regex.Match(d.Name, @"^(\d{8}-\d{6})-(\w+)$"); if (!m.Success || !DateTime.TryParseExact(m.Groups[1].Value, "yyyyMMdd-HHmmss", null, 0, out var q)) continue; var f = Ver(d.FullName).Where(x => DoJogo(x.Key, jogo)).ToList(); if (f.Count > 0) l.Add(new(d.Name, q, m.Groups[2].Value == "antes", f.Sum(x => x.Value.Length))); if (l.Count == 20) break; }
        return l;
    }
    public static bool Tem(string local, string nuvem, string jogo) => Ver(local).Keys.Concat(Ver(nuvem).Keys).Any(r => DoJogo(r, jogo));
    public static void Voltar(string local, string nuvem, string versao, string jogo)
    {
        if (!Regex.IsMatch(versao ?? "", @"^\d{8}-\d{6}-\w+$")) throw new Exception("Essa versão não existe mais"); string de = Path.Combine(nuvem, "_versoes", versao); var f = Ver(de).Where(x => DoJogo(x.Key, jogo)).ToList(); if (f.Count == 0) throw new Exception("Essa versão não existe mais");
        lock (um)
        {
            var agora = Ver(nuvem); string antes = Nova(nuvem, "antes"); foreach (var (r, _) in f) if (agora.TryGetValue(r, out var x) && !Guardado(nuvem, r, x)) Copiar(x.FullName, Path.Combine(antes, r));
            foreach (var (r, x) in f) { Copiar(x.FullName, Path.Combine(nuvem, r), true); if (local != "") { Copiar(x.FullName, Path.Combine(local, r)); File.SetLastWriteTimeUtc(Path.Combine(local, r), File.GetLastWriteTimeUtc(Path.Combine(nuvem, r))); } }
        }
    }
}
