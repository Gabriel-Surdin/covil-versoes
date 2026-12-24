// O que a Loja sugere. O gosto sai dos jogos com mais horas; os estilos que quase todo jogo tem ("Um jogador", "Ação")
// contam pouco. De 3 em 3 horas a escolha muda, e o que apareceu há pouco dá a vez a outros. Tudo é feito neste PC.
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Covil;

sealed partial class Precos
{
    sealed class Rodada { public long Numero { get; set; } = -1; public int Troca { get; set; } public int Base { get; set; } public List<string> Escolha { get; set; } = new(); public List<string> Vistos { get; set; } = new(); }
    static string ArquivoRodada => Path.Combine(Dados.Pasta, "sugestoes.json");
    Rodada rodada; static long Agora3h => DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 10800;

    // Dizem pouco sobre o gosto: Cooperativo on-line, 3D, Atmosférico, RPG de ação, Boa trama, Realístico, Indie, Ação, Aventura, Casual, Um jogador, Multijogador, 2D, Trilhas, Clássico…
    static readonly HashSet<int> Genericos = new() { 4182, 3859, 1756, 4166, 492, 19, 21, 597, 3871, 4191, 1742, 7208, 6971, 4231, 113, 5350, 1693, 4726, 3843, 1685, 3839, 7250, 4305, 4175, 4106, 1697, 3841, 12095, 6650, 4345, 4667, 5611, 3798, 4195, 4175 };
    static readonly HashSet<int> Fora = new() { 12095, 6650, 9130, 24904, 4345, 4667 }; // sexo, nudez e violência não viram motivo
    static int[] Tipicos(Jogo j) => j.Estilos.Where(e => !Genericos.Contains(e)).ToArray();

    sealed record Base(Jogo J, string Nome, double Horas, long Ultima);
    List<Base> Jogados(Meu t) => t.Jogados.Where(m => m.Minutos >= 30).Select(m => (m, j: DoMeu(m.App, m.Nome))).Where(x => x.j is { Estilos.Length: > 0 }).Select(x => new Base(x.j, x.m.Nome, x.m.Minutos / 60.0, x.m.Ultima)).ToList();

    Dictionary<int, double> Gosto(Meu t)
    {
        var g = new Dictionary<int, double>(); var l = Jogados(t); var fortes = l.Where(b => b.Horas >= 2).ToList(); if (fortes.Count >= 3) l = fortes; long recente = DateTimeOffset.UtcNow.AddDays(-60).ToUnixTimeSeconds();
        foreach (var b in l.OrderByDescending(b => b.Horas).Take(25)) for (int i = 0; i < b.J.Estilos.Length; i++) { int e = b.J.Estilos[i]; if (!Fora.Contains(e)) g[e] = g.GetValueOrDefault(e) + Math.Log(1 + b.Horas) * (1 - i * .07) * (Genericos.Contains(e) ? .25 : 1) * (b.Ultima > recente ? 1.4 : 1); }
        double n = g.Count > 0 ? g.Values.Max() : 0; return n > 0 ? g.ToDictionary(x => x.Key, x => x.Value / n) : g;
    }
    static double Combina(Jogo j, Dictionary<int, double> g) => j.Estilos.Sum(e => g.GetValueOrDefault(e));
    // Gosto, nota e quanta gente jogou; lançamento dos últimos anos ganha um empurrão
    double Valor(Jogo j, Dictionary<int, double> g, int hoje) => (g.Count == 0 ? 1 : Combina(j, g)) * (.6 + .4 * j.Nota / 100) * Math.Pow(Math.Log10(Math.Max(10, j.Votos)) / 5, 1.2) * (hoje - j.Dia < 900 ? 1.12 : 1);

    // Um número entre 0 e 1 que é sempre o mesmo para este jogo nesta rodada
    static double Sorte(string id, long r) { uint h = 2166136261; foreach (char c in id + "|" + r) { h ^= c; h *= 16777619; } h ^= h >> 13; h *= 1540483477; h ^= h >> 15; return h / (double)uint.MaxValue; }
    long Vez => rodada.Numero * 1000 + rodada.Troca;

    // Passou das 3 horas, ou a pessoa pediu outras
    public void Girar(bool pediram)
    {
        lock (trava) { rodada ??= LerRodada(); if (!pediram && rodada.Numero == Agora3h) return; Virar(pediram); }
        Renovar();
    }
    static Rodada LerRodada() { try { if (File.Exists(ArquivoRodada)) return JsonSerializer.Deserialize<Rodada>(File.ReadAllText(ArquivoRodada)) ?? new(); } catch { } return new(); }
    void Virar(bool pediram) { rodada.Vistos = rodada.Escolha.Concat(rodada.Vistos).Distinct().Take(60).ToList(); rodada.Escolha = new(); rodada.Troca = pediram && rodada.Numero == Agora3h ? rodada.Troca + 1 : 0; rodada.Numero = Agora3h; }

    // 5 em cima (em promoção, se houver) e 12 logo abaixo. Dentro da mesma rodada a escolha não muda.
    (List<Jogo> Cima, List<Jogo> Mais) Sugerir(Meu t, Dictionary<int, double> g)
    {
        lock (trava) { rodada ??= LerRodada(); if (rodada.Numero != Agora3h) Virar(false); }
        int hoje = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400); var pode = jogos.Values.Where(j => Serve(j, t)).ToList(); var bons = pode.Where(j => j.Votos >= 3000 && j.Nota >= 78).ToList(); if (bons.Count < 60) bons = pode.Where(Bom).ToList();
        var guardados = rodada.Escolha.Select(x => jogos.GetValueOrDefault(x)).Where(j => j != null && Serve(j, t)).ToList();
        int quantos = t.Jogados.Count(m => m.Minutos >= 30); // na primeira vez a biblioteca vai chegando: com bem mais jogos, escolhe de novo
        if (guardados.Count >= 14 && quantos <= rodada.Base * 1.3 + 2) return (guardados.Take(5).ToList(), guardados.Skip(5).ToList());
        var vistos = rodada.Vistos.ToHashSet(); var curtos = Curtos(t);
        var l = bons.Select(j => (j, v: Valor(j, g, hoje))).OrderByDescending(x => x.v).Where(x => !curtos.Contains(Chave(Curto(x.j.Nome)))).Take(170).Select(x => (x.j, v: x.v * (.7 + .6 * Sorte(x.j.Id, Vez)) * (vistos.Contains(x.j.Id) ? .55 : 1))).OrderByDescending(x => x.v).Select(x => x.j).ToList();
        var cima = l.Where(j => j.Corte >= 20 && j.Foto != "").Take(5).ToList(); if (cima.Count < 5) cima = cima.Concat(l.Where(j => !cima.Contains(j))).Take(5).ToList();
        var mais = l.Where(j => !cima.Contains(j)).Take(12).ToList();
        if (t.Jogados.Count > 0) lock (trava) { rodada.Base = quantos; rodada.Escolha = cima.Concat(mais).Select(j => j.Id).ToList(); try { File.WriteAllText(ArquivoRodada, JsonSerializer.Serialize(rodada)); } catch (Exception e) { Dados.Log("sugestões: " + e.Message); } }
        return (cima, mais);
    }

    // "Porque você joga <jogo> e <jogo>": os da pessoa que têm mais estilos típicos em comum com este
    string Porque(Jogo j, List<Base> meus)
    {
        var e = Tipicos(j); var l = meus.Where(b => b.Horas >= 2).Select(b => (b, n: Tipicos(b.J).Intersect(e).Sum(x => raro.GetValueOrDefault(x)), c: Tipicos(b.J).Intersect(e).Count())).Where(x => x.c >= 2).OrderByDescending(x => x.n * Math.Log(2 + x.b.Horas)).Select(x => Curto(x.b.Nome)).Distinct().Take(2).ToList();
        return l.Count == 0 ? "" : "Porque você joga " + (l.Count == 2 && l[0].Length + l[1].Length <= 52 ? l[0] + " e " + l[1] : l[0]);
    }
    static HashSet<string> Curtos(Meu t) => t.Jogados.Select(m => Chave(Curto(m.Nome))).ToHashSet(); // quem tem a edição especial não precisa da comum
    static string Curto(string n) { string s = Regex.Replace(Regex.Replace(n, "[®™©]", ""), @"\s*[:\-–(]?\s*\b(Special|Definitive|Complete|Enhanced|Ultimate|Deluxe|Gold|Game of the Year|GOTY|Anniversary|Remastered|Legendary|Director'?s Cut)\b.*$", "", RegexOptions.IgnoreCase).Trim(' ', ':', '-', '–'); return s.Length >= 3 ? s : n; }

    // Fileiras "Porque você jogou X": os últimos com 3 horas ou mais; cada uma pede os estilos principais do jogo juntos
    List<(string Jogo, List<Jogo> Itens)> PorqueJogou(Meu t, List<Base> meus, Func<IEnumerable<Jogo>, int, List<Jogo>> usa)
    {
        var r = new List<(string, List<Jogo>)>(); var curtos = Curtos(t); var ja = new HashSet<string>(); var pode = jogos.Values.Where(j => Serve(j, t) && j.Votos >= 500 && j.Nota >= 75).ToList();
        foreach (var b in meus.Where(b => b.Ultima > 0 && b.Horas >= 3).OrderByDescending(b => b.Ultima))
        {
            if (r.Count == 4) break; var tip = Tipicos(b.J); if (tip.Length < 2) continue; var chave = tip.Take(3).ToArray(); if (!ja.Add(string.Join(",", chave.OrderBy(x => x)))) continue; // mesma receita de outro jogo daria a mesma fileira
            var junto = pode.Where(j => chave.All(e => Array.IndexOf(j.Estilos, e) >= 0)).ToList(); if (junto.Count < 14) junto = junto.Concat(pode.Where(j => !junto.Contains(j) && chave.Count(e => Array.IndexOf(j.Estilos, e) >= 0) >= 2)).ToList();
            double V(Jogo j) => Math.Log(1 + j.Votos) * j.Nota * (1 + .3 * tip.Intersect(j.Estilos).Sum(e => raro.GetValueOrDefault(e)));
            var l = usa(junto.OrderByDescending(V).Where(j => !curtos.Contains(Chave(Curto(j.Nome)))).Take(26).OrderByDescending(j => V(j) * (.8 + .4 * Sorte(j.Id, Vez))), 12); if (l.Count >= 6) r.Add((b.Nome, l));
        }
        return r;
    }

    // ---- DLCs em promoção dos jogos mais jogados ----
    List<Jogo> dlcs = new(); DateTime dlcsQuando; bool dlcsVindo;
    public Func<HashSet<int>> DlcsQueTenho = () => new();
    async Task BuscarDlcs(Meu t)
    {
        if (dlcsVindo || DateTime.Now - dlcsQuando < TimeSpan.FromHours(6) || t.Jogados.Count == 0 || jogos.Count == 0) return; dlcsVindo = true;
        try
        {
            var apps = t.Jogados.Where(m => m.App > 0 && m.Minutos >= 300).OrderByDescending(m => m.Minutos).Take(12).Select(m => m.App).ToList(); var ids = new List<int>();
            foreach (var a in apps) { var f = await Covil.Lojas.SteamFicha.Buscar(a); ids.AddRange((f?["dlcs"] as System.Text.Json.Nodes.JsonArray ?? new()).Select(x => (int)x).Take(20)); await Task.Delay(400); }
            var donos = DlcsQueTenho(); ids = ids.Where(a => !donos.Contains(a)).Distinct().ToList(); if (ids.Count > 0) await Covil.Lojas.SteamDetalhes.Buscar(ids, TimeSpan.FromHours(12));
            dlcs = ids.Select(a => Pegar("app:" + a)).Where(j => j is { SemPreco: false, Adulto: false } && j.Corte >= 20).OrderByDescending(j => j.Corte).Take(12).ToList(); dlcsQuando = DateTime.Now; if (dlcs.Count > 0) Renovar();
        }
        catch (Exception e) { Dados.Log("dlcs: " + e.Message); dlcsQuando = DateTime.Now.AddHours(-5); }
        finally { dlcsVindo = false; }
    }
}
