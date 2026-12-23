// Entrar na Steam: abre a página OFICIAL de login numa janela separada, com um navegador só dela
// (%LOCALAPPDATA%\Covil\lojas\steam). A senha é digitada na página da Steam; o Covil não vê nem guarda.
// Depois de entrar, o Covil abre a página da loja que lista o que a conta tem (dynamicstore/userdata) e lê só os
// números dos jogos. A chave de acesso fica nos cookies desse navegador, protegidos pelo Windows; nunca é copiada.
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Covil.Lojas;

static class SteamConta
{
    const string Loja = "https://store.steampowered.com/", Lista = Loja + "dynamicstore/userdata/";
    static string PastaLogin => Path.Combine(Dados.Pasta, "lojas", "steam");
    static string Arquivo => Path.Combine(Dados.Pasta, "steam.json");

    public static HashSet<int> Donos { get; private set; } = new();
    public static HashSet<int> Desejos { get; private set; } = new(); // lista de desejos da conta
    public static bool Conectada { get; private set; }
    public static bool PrecisaEntrar { get; private set; }
    public static DateTime? Quando { get; private set; }
    public static bool Respondeu { get; private set; } // na última conferida, a Steam respondeu? (sem internet, não)

    public static void Carregar()
    {
        try
        {
            if (!File.Exists(Arquivo) || JsonNode.Parse(File.ReadAllText(Arquivo)) is not JsonObject o) return;
            Donos = (o["donos"] as JsonArray)?.Select(x => (int)x).ToHashSet() ?? new();
            Desejos = (o["desejos"] as JsonArray)?.Select(x => (int)x).ToHashSet() ?? new();
            Conectada = Donos.Count > 0; Quando = (DateTime?)o["quando"]; PrecisaEntrar = (bool?)o["entrar"] ?? false; if (o["desejos"] == null) Quando = null; // guardado antes de existir a lista de desejos: confere a conta de novo já
        }
        catch (Exception e) { Dados.Log("conta steam: " + e.Message); }
    }

    static void Gravar()
    {
        try
        {
            File.WriteAllText(Arquivo + ".tmp", new JsonObject { ["donos"] = new JsonArray(Donos.Select(i => (JsonNode)i).ToArray()), ["desejos"] = new JsonArray(Desejos.Select(i => (JsonNode)i).ToArray()), ["quando"] = Quando, ["entrar"] = PrecisaEntrar }.ToJsonString());
            File.Move(Arquivo + ".tmp", Arquivo, true);
        }
        catch (Exception e) { Dados.Log("conta steam (gravar): " + e.Message); }
    }

    static bool DaSteam(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https" &&
        new[] { "steampowered.com", "steamcommunity.com" }.Any(d => u.Host == d || u.Host.EndsWith("." + d));

    static Form aberta;

    // Com janela: a pessoa entra. Sem janela: só confere de novo com a sessão que já existe.
    public static async Task<bool> Entrar(Form dona, bool comJanela)
    {
        if (aberta != null) { if (comJanela && aberta.Visible) aberta.Activate(); return false; }
        var fim = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var f = aberta = new Form { Text = "Entrar na Steam", Icon = dona.Icon, Size = new Size(1000, 780), MinimumSize = new Size(600, 500), StartPosition = FormStartPosition.CenterScreen, BackColor = Color.FromArgb(23, 26, 33), ShowInTaskbar = comJanela };
        var web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = f.BackColor };
        // Enquanto a lista chega, a pessoa vê este recado, e não a página crua de dados
        var recado = new Label { Dock = DockStyle.Fill, Text = "Trazendo seus jogos…", ForeColor = Color.White, BackColor = f.BackColor, Font = new Font("Segoe UI", 14f), TextAlign = ContentAlignment.MiddleCenter, Visible = false };
        f.Controls.Add(web); f.Controls.Add(recado); Respondeu = false;
        f.FormClosed += (s, e) => fim.TrySetResult(false);
        try
        {
            _ = f.Handle;
            if (comJanela) f.Show(dona);
            var env = await CoreWebView2Environment.CreateAsync(null, PastaLogin);
            await web.EnsureCoreWebView2Async(env);
            var w = web.CoreWebView2;
            w.Settings.AreDevToolsEnabled = false; w.Settings.IsPasswordAutosaveEnabled = false; w.Settings.IsGeneralAutofillEnabled = false; w.Settings.IsStatusBarEnabled = false;
            w.NavigationStarting += (s, e) => { if (!DaSteam(e.Uri)) { e.Cancel = true; return; } recado.Visible = e.Uri.StartsWith(Lista); if (recado.Visible) recado.BringToFront(); }; // esta janela só abre a Steam
            w.NewWindowRequested += (s, e) => { e.Handled = true; if (DaSteam(e.Uri)) w.Navigate(e.Uri); };
            w.SourceChanged += (s, e) => { if (Uri.TryCreate(w.Source, UriKind.Absolute, out var u)) f.Text = "Entrar na Steam (" + u.Host + ")"; };
            int vazias = 0;
            w.NavigationCompleted += async (s, e) =>
            {
                try
                {
                    if (e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return; // trocou de página no meio
                    if (!e.IsSuccess) { recado.Visible = false; if (!comJanela) fim.TrySetResult(false); return; } // sem internet
                    if (!Uri.TryCreate(w.Source, UriKind.Absolute, out var u) || u.Host != "store.steampowered.com") return;
                    if (u.AbsolutePath.StartsWith("/dynamicstore/userdata"))
                    {
                        string texto = JsonSerializer.Deserialize<string>(await w.ExecuteScriptAsync("document.body.innerText")) ?? "";
                        var ids = Ler(texto); Respondeu = texto.Contains("rgOwnedApps");
                        if (ids.Count > 0)
                        {
                            Donos = ids; Desejos = Ler(texto, "rgWishlist"); Conectada = true; PrecisaEntrar = false; Quando = DateTime.Now; Gravar();
                            Dados.Log("steam: a conta tem " + ids.Count + " itens");
                            fim.TrySetResult(true);
                        }
                        else if (comJanela && vazias++ < 1) w.Navigate(Loja + "login/?redir=");
                        else fim.TrySetResult(false);
                    }
                    else if (!u.AbsolutePath.StartsWith("/login")) w.Navigate(Lista + "?t=" + DateTimeOffset.Now.ToUnixTimeSeconds()); // entrou: pega a lista
                }
                catch (Exception x) { Dados.Log("steam (login): " + x.Message); }
            };
            w.Navigate(comJanela && !Conectada ? Loja + "login/" : Loja); // a página da loja renova a sessão sozinha
            var ok = comJanela ? await fim.Task : await Task.WhenAny(fim.Task, Task.Delay(60000)) == fim.Task && fim.Task.Result;
            if (!ok && !comJanela && Conectada && Respondeu) { PrecisaEntrar = true; Gravar(); Dados.Log("steam: a conta precisa entrar de novo"); }
            return ok;
        }
        catch (Exception e) { Dados.Log("steam (janela): " + e.Message); return false; }
        finally { aberta = null; try { web.Dispose(); f.Dispose(); } catch { } }
    }

    // {"rgOwnedApps":[10,20,...], ...}
    public static HashSet<int> Ler(string json, string lista = "rgOwnedApps")
    {
        try { return (JsonNode.Parse(json)?[lista] as JsonArray)?.Select(x => (int)x).Where(i => i > 0).ToHashSet() ?? new(); }
        catch { return new(); }
    }

    public static void Sair()
    {
        Donos = new(); Desejos = new(); Conectada = false; PrecisaEntrar = false; Quando = null;
        try { File.Delete(Arquivo); } catch { }
        try { if (Directory.Exists(PastaLogin)) Directory.Delete(PastaLogin, true); } catch (Exception e) { Dados.Log("steam (sair): " + e.Message); }
    }
}
