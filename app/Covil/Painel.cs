// O painel por cima do jogo (botão Home): uma janela pequena, sempre na frente, com a página painel.html.
// Nasce no primeiro uso e é descartada pouco depois de fechar, para a memória ficar com o jogo.
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Covil;

sealed class Painel : Form
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool liga);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr x);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint c, uint t);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int t);

    readonly Func<Task<CoreWebView2Environment>> ambiente; readonly Action<JsonObject> pedido; readonly System.Windows.Forms.Timer descartar = new() { Interval = 60000 }, vigia = new() { Interval = 200 }; bool firme; int fora;
    WebView2 web; bool pronta; IntPtr jogo; object dados; public bool Aberto { get; private set; }

    public Painel(Func<Task<CoreWebView2Environment>> ambiente, Action<JsonObject> pedido)
    {
        this.ambiente = ambiente; this.pedido = pedido; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(14, 14, 16); Text = "Covil, menu do jogo"; KeyPreview = true;
        descartar.Tick += (s, e) => { descartar.Stop(); if (!Aberto) Soltar(); }; Controle.Tecla += t => { try { if (IsHandleCreated) BeginInvoke(() => Enviar(new { tipo = "tecla", tecla = t })); } catch { } };
        // Jogo em tela cheia às vezes puxa a frente de volta enquanto o painel abre: insiste. Depois de firme, perder a frente é a pessoa ter ido para outro lugar
        vigia.Tick += (s, e) => { if (!Aberto) { vigia.Stop(); return; } if (GetForegroundWindow() == Handle) { fora = 0; firme = true; } else if (!firme) { if (++fora <= 10) { Frente(Handle); web?.Focus(); if (fora == 10) Dados.Log("painel: não ficou na frente"); } } else if (++fora >= 2) Fechar(false); };
    }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; return p; } } // fora do Alt+Tab
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int redondo = 2; DwmSetWindowAttribute(Handle, 33, ref redondo, 4); }

    public async Task Abrir(object d)
    {
        descartar.Stop(); dados = d; if (Aberto) { Enviar(d); return; } jogo = GetForegroundWindow(); var t = Screen.FromHandle(jogo).Bounds; float k = Math.Max(1f, t.Height / 1080f); int m = (int)(34 * k), l = (int)Math.Min(t.Width - 2 * m, 440 * k);
        Aberto = true; firme = false; fora = 0; vigia.Start(); Controle.ComPainel = true; Bounds = new Rectangle(t.X + m, t.Y + m, l, t.Height - 2 * m); Show(); Bounds = new Rectangle(t.X + m, t.Y + m, l, t.Height - 2 * m); Frente(Handle); Dados.Log("painel aberto");
        try
        {
            if (web == null)
            {
                web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor }; Controls.Add(web); await web.EnsureCoreWebView2Async(await ambiente()); var w = web.CoreWebView2; w.Settings.AreDefaultContextMenusEnabled = false; w.Settings.AreDevToolsEnabled = Dados.Dev; w.Settings.IsStatusBarEnabled = false; w.Settings.IsZoomControlEnabled = false; w.Settings.AreBrowserAcceleratorKeysEnabled = false;
                w.SetVirtualHostNameToFolderMapping("covil.app", Dados.Interface, CoreWebView2HostResourceAccessKind.DenyCors); w.SetVirtualHostNameToFolderMapping("imagens.covil.app", Dados.PastaImagens, CoreWebView2HostResourceAccessKind.Allow);
                w.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith("https://covil.app/")) e.Cancel = true; }; w.NewWindowRequested += (s, e) => e.Handled = true;
                w.WebMessageReceived += (s, e) => { if (!e.Source.StartsWith("https://covil.app/")) return; try { var x = JsonNode.Parse(e.WebMessageAsJson) as JsonObject; if ((string)x?["tipo"] == "pronto") { pronta = true; Enviar(dados); } else BeginInvoke(() => pedido(x)); } catch (Exception z) { Dados.Log("painel: " + z.Message); } };
                w.Navigate("https://covil.app/painel.html");
            }
            else { web.Visible = true; Enviar(d); }
            web.ZoomFactor = k * 96f / DeviceDpi; web.Focus();
        }
        catch (Exception e) { Dados.Log("painel: " + e.Message); Fechar(true); Soltar(); }
    }
    public void Mandar(object m) { if (Aberto) Enviar(m); }
    void Enviar(object m) { if (pronta) try { web?.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(m)); } catch { } }

    // devolve: o jogo volta para a frente
    public bool JogoNaFrente => GetForegroundWindow() == jogo;
    public void Fechar(bool devolve) { if (!Aberto) return; Aberto = false; Controle.ComPainel = false; Hide(); if (web != null) web.Visible = false; if (devolve && jogo != IntPtr.Zero) Frente(jogo); descartar.Start(); Dados.Log("painel fechado"); }
    void Soltar() { pronta = false; var v = web; web = null; if (v == null) return; Controls.Remove(v); try { v.Dispose(); } catch { } }

    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    public static void Trazer(IntPtr h) { if (IsIconic(h)) ShowWindow(h, 9); Frente(h); }
    // Tecla para o jogo que voltou para a frente (save rápido dos emuladores)
    public static void Apertar(byte vk) { byte s = (byte)MapVirtualKey(vk, 0); keybd_event(vk, s, 0, UIntPtr.Zero); Thread.Sleep(90); keybd_event(vk, s, 2, UIntPtr.Zero); }
    // O Windows só deixa trocar a janela da frente para quem está nela: junta as duas por um instante
    public static void Frente(IntPtr h)
    {
        var f = GetForegroundWindow(); if (f == h || h == IntPtr.Zero) return; uint a = GetWindowThreadProcessId(f, IntPtr.Zero), eu = GetCurrentThreadId(); bool ligou = a != 0 && a != eu && AttachThreadInput(eu, a, true);
        keybd_event(0xE8, 0, 0, UIntPtr.Zero); keybd_event(0xE8, 0, 2, UIntPtr.Zero); // tecla sem uso: dá ao Covil o direito de trocar a janela da frente
        BringWindowToTop(h); SetForegroundWindow(h); if (ligou) AttachThreadInput(eu, a, false);
    }
}
