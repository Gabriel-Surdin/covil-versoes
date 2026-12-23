// O Covil enquanto está rodando: a janela e o ícone perto do relógio.
// O X da janela só esconde (o Covil continua no ícone), a não ser que a pessoa escolha "Fechar de vez" em Ajustes.
using System.Runtime.InteropServices;

namespace Covil;

sealed class Contexto : ApplicationContext
{
    readonly Janela janela;
    readonly NotifyIcon icone;
    bool saindo;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int valor, int tam);

    public Contexto(bool escondido)
    {
        janela = new Janela(this);
        janela.FormClosing += (s, e) =>
        {
            // Outro programa pedindo para fechar (a Ilhota, por exemplo) chega como TaskManagerClosing: vale o mesmo que o X
            if (saindo || e.CloseReason == CloseReason.WindowsShutDown) return;
            e.Cancel = true;
            // Depois que o aviso de fechar terminar: falar com o WebView2 no meio dele trava a janela
            janela.BeginInvoke(Ajustes.FecharDeVez ? Sair : janela.Esconder);
        };

        var menu = new ContextMenuStrip { ShowImageMargin = false, Renderer = new MenuEscuro(), BackColor = MenuEscuro.Fundo, ForeColor = Color.White, Font = new Font("Segoe UI", 9.5f), Padding = new Padding(4) };
        menu.HandleCreated += (s, e) => { int redondo = 2; DwmSetWindowAttribute(menu.Handle, 33, ref redondo, 4); };
        void Item(string nome, Action a) => menu.Items.Add(new ToolStripMenuItem(nome, null, (s, e) => a()) { Padding = new Padding(8, 6, 24, 6) });
        Item("Abrir o Covil", () => janela.Mostrar());
        Item("Ajustes", () => janela.Mostrar("ajustes"));
        menu.Items.Add(new ToolStripSeparator());
        Item("Sair do Covil", Sair);

        icone = new NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath), Text = "Covil", ContextMenuStrip = menu, Visible = true };
        icone.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) janela.Mostrar(); };

        // Com a janela guardada, o Windows (e a Ilhota) mostram o aviso; com ela aberta, a página mostra
        janela.Biblioteca.Pronto += nome =>
        {
            if (janela.Visible) janela.Enviar(new { tipo = "avisar", texto = nome + " está pronto para jogar" });
            else icone.ShowBalloonTip(5000, nome, "Pronto para jogar", ToolTipIcon.None);
        };
        string avisoLeva = "biblioteca"; janela.Biblioteca.Pronto += _ => avisoLeva = "biblioteca";
        janela.Biblioteca.Aviso += (titulo, texto, tela) => { if (janela.Visible) { janela.Enviar(new { tipo = "avisar", texto = titulo, leva = tela }); return; } avisoLeva = tela; icone.ShowBalloonTip(5000, titulo, texto, ToolTipIcon.None); };
        janela.Biblioteca.MostrarTela = (tela, jogo) => janela.Mostrar(tela, jogo);
        icone.BalloonTipClicked += (s, e) => janela.Mostrar(avisoLeva);

        Atualizacao.Comecar(janela.Enviar, () => janela.Visible, Sair);
        if (!escondido) janela.Mostrar();
    }

    public void Sair()
    {
        if (saindo) return;
        saindo = true;
        Dados.Log("saindo"); janela.Biblioteca.Fechar();
        janela.SalvarPosicao();
        icone.Visible = false;
        icone.Dispose();
        janela.Close();
        ExitThread();
    }
}

// Menu do ícone com a cara da família: escuro, sem bordas do Windows
sealed class MenuEscuro : ToolStripRenderer
{
    public static readonly Color Fundo = Color.FromArgb(22, 22, 22);
    static readonly Color Passando = Color.FromArgb(46, 46, 46);

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using var b = new SolidBrush(Fundo); e.Graphics.FillRectangle(b, e.AffectedBounds); }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        using var b = new SolidBrush(e.Item.Selected ? Passando : Fundo);
        e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using var p = new Pen(Passando); e.Graphics.DrawLine(p, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2); }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Color.White; base.OnRenderItemText(e); }
}
