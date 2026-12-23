// Atualização automática.
// Confere o GitHub 1 minuto depois de abrir e depois a cada 6 horas (e na hora, pelo botão "Procurar agora").
// Se tiver versão nova, baixa o instalador em segundo plano e confere o código (SHA-256) publicado junto.
// A instalação acontece:
//  - na próxima vez que o Covil abrir (normalmente ao ligar o PC), ou
//  - quando a janela estiver fechada (o Covil só no ícone perto do relógio), ou
//  - na hora, pelo botão "Instalar agora".
// Se a versão nova não abrir, a anterior volta sozinha (Vigia.cs) e aquela versão não é tentada de novo.
// Quando a API do GitHub não responde (há redes que bloqueiam), usa o link público releases/latest.
// O instalador é por usuário (não pede administrador): fecha o Covil, instala por cima e abre de novo.
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Covil;

static class Atualizacao
{
    // Onde ficam as versões publicadas (página Releases do repositório público, só com os instaladores)
    const string Repositorio = "Gabriel-Surdin/covil-versoes";
    const string NomeInstalador = "Covil-Instalador.exe";

    static string ArquivoPendente => Path.Combine(Dados.PastaAtualizacao, "pendente.json");
    static readonly SemaphoreSlim uma = new(1, 1);
    static System.Threading.Timer timer;

    record Pendente(string Versao, string Arquivo, string Sha256, int Tentativas);

    static Action<object> enviar = _ => { };
    static Func<bool> janelaAberta = () => true;
    static Action sair = () => { };
    static SynchronizationContext tela;

    static string estado = "nunca";
    static string versaoNova;

    public static void Comecar(Action<object> mandar, Func<bool> aberta, Action fechar)
    {
        enviar = mandar; janelaAberta = aberta; sair = fechar; tela = SynchronizationContext.Current;
        var p = LerPendente();
        if (p != null && MaisNova(p.Versao, Dados.Versao)) { estado = "pronta"; versaoNova = p.Versao; }
        timer = new System.Threading.Timer(_ => { if (Ajustes.AtualizarSozinho) Procurar(false); }, null, TimeSpan.FromMinutes(1), TimeSpan.FromHours(6));
    }

    // O que a página mostra em Configurações > Atualizações
    public static object Estado()
    {
        string ultima = (string)Dados.LerConfig()["atualizacao_ultima"];
        return new { tipo = "atualizacao", estado, versao = versaoNova, ultima };
    }

    static void Mudar(string e, string versao = null)
    {
        estado = e; if (versao != null) versaoNova = versao;
        enviar(Estado());
    }

    public static async void Procurar(bool manual)
    {
        if (!await uma.WaitAsync(0)) return;
        try
        {
            Mudar("conferindo");
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Covil", Dados.Versao.Split('-')[0]));
            var achada = await PelaApi(http) ?? await PeloLink();
            if (achada == null) { Mudar("sem-acesso"); return; }
            string versao = achada;

            var c = Dados.LerConfig(); c["atualizacao_ultima"] = DateTime.Now.ToString("s"); Dados.SalvarConfig(c);
            if (!MaisNova(versao, Dados.Versao) || versao == (string)c["atualizacao_ruim"]) { Mudar("em-dia"); return; }

            var p = LerPendente();
            if (p != null && p.Versao == versao && Valido(p)) { Mudar("pronta", versao); TalvezInstalar(); return; }

            string baixa = $"https://github.com/{Repositorio}/releases/download/v{versao}/", urlExe = baixa + NomeInstalador, urlHash = baixa + "SHA256.txt";
            Mudar("baixando", versao);
            string esperado = (await http.GetStringAsync(urlHash)).Split(' ', '\t', '\r', '\n')[0].Trim().ToLowerInvariant();
            Directory.CreateDirectory(Dados.PastaAtualizacao);
            string destino = Path.Combine(Dados.PastaAtualizacao, $"Covil-{versao}.exe");
            await using (var s = await http.GetStreamAsync(urlExe))
            await using (var f = File.Create(destino)) await s.CopyToAsync(f);

            p = new Pendente(versao, destino, esperado, 0);
            if (!Valido(p)) { Dados.Log("atualização: o arquivo baixado não confere, apagado"); File.Delete(destino); Mudar("sem-acesso"); return; }
            File.WriteAllText(ArquivoPendente, JsonSerializer.Serialize(p));
            Dados.Log("atualização " + versao + " baixada");
            Mudar("pronta", versao);
            TalvezInstalar();
        }
        catch (Exception e) { Dados.Log("atualização: " + e.Message); Mudar("sem-acesso"); }
        finally { uma.Release(); }
    }

    static async Task<string> PelaApi(HttpClient http)
    {
        try
        {
            using var resp = await http.GetAsync($"https://api.github.com/repos/{Repositorio}/releases/latest");
            if (!resp.IsSuccessStatusCode) { Dados.Log("atualização: GitHub respondeu " + (int)resp.StatusCode); return null; }
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            return Limpa(doc.RootElement.GetProperty("tag_name").GetString());
        }
        catch (Exception e) { Dados.Log("atualização (api): " + e.Message); return null; }
    }

    // Plano B: o link da última versão redireciona para .../releases/tag/vX.Y.Z
    static async Task<string> PeloLink()
    {
        try
        {
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };
            using var resp = await http.GetAsync($"https://github.com/{Repositorio}/releases/latest");
            string para = resp.Headers.Location?.ToString() ?? "";
            int i = para.IndexOf("/tag/", StringComparison.Ordinal);
            return i < 0 ? null : Limpa(para[(i + 5)..]);
        }
        catch (Exception e) { Dados.Log("atualização (link): " + e.Message); return null; }
    }

    // O número vira nome de arquivo e endereço: só aceita algo como 1.2.3
    static string Limpa(string tag)
    {
        string v = (tag ?? "").TrimStart('v');
        return System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d+\.\d+\.\d+$") ? v : null;
    }

    // Com a janela fechada (só no ícone), instala sem incomodar e volta para o ícone
    static void TalvezInstalar()
    {
        Na(() => { if (!janelaAberta() && Ajustes.AtualizarSozinho) Instalar(escondido: true); });
    }

    public static void AoEsconder()
    {
        if (estado == "pronta") TalvezInstalar();
    }

    public static void InstalarAgora() => Na(() => Instalar(escondido: false));

    static void Instalar(bool escondido)
    {
        var p = LerPendente();
        if (p == null || !Valido(p)) { Mudar("sem-acesso"); return; }
        Rodar(p, escondido);
        sair();
    }

    static void Na(Action a) { if (tela != null) tela.Post(_ => a(), null); else a(); }

    // Chamado no começo do Program: se tem atualização baixada e válida, roda o instalador e o Covil não abre agora.
    public static bool AplicarPendente(bool escondido)
    {
        try
        {
            var p = LerPendente();
            if (p == null || !Ajustes.AtualizarSozinho) return false;
            if (!MaisNova(p.Versao, Dados.Versao) || p.Tentativas >= 2 || p.Versao == (string)Dados.LerConfig()["atualizacao_ruim"] || !Valido(p)) { Limpar(); return false; }
            File.WriteAllText(ArquivoPendente, JsonSerializer.Serialize(p with { Tentativas = p.Tentativas + 1 }));
            Rodar(p, escondido);
            return true;
        }
        catch (Exception e) { Dados.Log("atualização (aplicar): " + e.Message); return false; }
    }

    static void Rodar(Pendente p, bool escondido)
    {
        Dados.Log("instalando a atualização " + p.Versao);
        string args = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-" + (escondido ? " /ABRIR=--logon" : "");
        bool guardada = Vigia.Guardar();
        using var i = Process.Start(new ProcessStartInfo(p.Arquivo, args) { UseShellExecute = true });
        if (guardada && i != null) Vigia.Comecar(p.Versao, i.Id, escondido);
    }

    static Pendente LerPendente()
    {
        try { return File.Exists(ArquivoPendente) ? JsonSerializer.Deserialize<Pendente>(File.ReadAllText(ArquivoPendente)) : null; }
        catch { return null; }
    }

    static bool Valido(Pendente p)
    {
        if (!File.Exists(p.Arquivo) || string.IsNullOrEmpty(p.Sha256)) return false;
        using var f = File.OpenRead(p.Arquivo);
        return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant() == p.Sha256;
    }

    static void Limpar() { try { Directory.Delete(Dados.PastaAtualizacao, true); } catch { } }

    // "0.2.0" é mais nova que "0.1.3" e que "0.1.0-dev.12"
    static bool MaisNova(string nova, string atual)
    {
        static Version V(string s) { var b = s.Split('-')[0]; return Version.TryParse(b, out var v) ? v : new Version(0, 0); }
        var vn = V(nova); var va = V(atual);
        if (vn != va) return vn > va;
        return !nova.Contains('-') && atual.Contains('-'); // mesma base: a final ganha da de teste
    }
}
