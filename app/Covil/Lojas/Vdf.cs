// Leitor dos arquivos de texto da Steam (.vdf e .acf): "chave" "valor" e "chave" { ... }.
using System.Text;

namespace Covil.Lojas;

sealed class Vdf
{
    readonly Dictionary<string, object> itens = new(StringComparer.OrdinalIgnoreCase);
    static readonly Vdf Nada = new();

    public IEnumerable<(string Chave, Vdf No)> Nos => itens.Where(k => k.Value is Vdf).Select(k => (k.Key, (Vdf)k.Value));
    public Vdf No(params string[] caminho)
    {
        var n = this;
        foreach (var c in caminho) { if (n.itens.TryGetValue(c, out var v) && v is Vdf f) n = f; else return Nada; }
        return n;
    }
    public string Texto(string chave) => itens.TryGetValue(chave, out var v) && v is string s ? s : "";
    public long Numero(string chave) => long.TryParse(Texto(chave), out long n) ? n : 0;

    public static Vdf Ler(string texto)
    {
        int i = 0, fundo = 0;
        string Palavra()
        {
            var b = new StringBuilder();
            if (texto[i] == '"')
            {
                for (i++; i < texto.Length && texto[i] != '"'; i++)
                {
                    if (texto[i] == '\\' && i + 1 < texto.Length) { i++; b.Append(texto[i] switch { 'n' => '\n', 't' => '\t', var c => c }); }
                    else b.Append(texto[i]);
                }
                i++;
            }
            else while (i < texto.Length && !char.IsWhiteSpace(texto[i]) && texto[i] is not ('{' or '}' or '"')) b.Append(texto[i++]);
            return b.ToString();
        }
        void Pular()
        {
            while (i < texto.Length)
            {
                if (char.IsWhiteSpace(texto[i]) || texto[i] == '\uFEFF') i++;
                else if (texto[i] == '/' && i + 1 < texto.Length && texto[i + 1] == '/') { while (i < texto.Length && texto[i] != '\n') i++; }
                else break;
            }
        }
        Vdf Bloco()
        {
            var n = new Vdf();
            if (++fundo > 64) throw new FormatException("arquivo da Steam fundo demais");
            while (true)
            {
                Pular();
                if (i >= texto.Length) break;
                if (texto[i] == '}') { i++; break; }
                if (texto[i] == '{') { i++; Bloco(); continue; }
                string chave = Palavra();
                Pular();
                if (i >= texto.Length) break;
                if (texto[i] == '{') { i++; n.itens[chave] = Bloco(); }
                else if (texto[i] == '}') { n.itens[chave] = ""; }
                else n.itens[chave] = Palavra();
            }
            fundo--;
            return n;
        }
        return Bloco();
    }

    // A Steam pode estar gravando o arquivo agora: abre sem travar e devolve vazio se não der
    public static Vdf Arquivo(string caminho)
    {
        try
        {
            if (!File.Exists(caminho)) return Nada;
            using var f = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var l = new StreamReader(f, Encoding.UTF8);
            return Ler(l.ReadToEnd());
        }
        catch (Exception e) { Dados.Log("ler " + Path.GetFileName(caminho) + ": " + e.Message); return Nada; }
    }
}
