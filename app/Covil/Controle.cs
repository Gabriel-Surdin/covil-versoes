// Botão Home (guia) do controle. O Windows não entrega esse botão para as páginas, então o Covil lê direto do controle
// (XInput). Controle sem ele: Select e Start juntos por meio segundo. Só trabalha com um jogo aberto ou com a janela à vista.
using System.Runtime.InteropServices;

namespace Covil;

static class Controle
{
    [StructLayout(LayoutKind.Sequential)] struct Estado { public uint Pacote; public ushort Botoes; public byte GatilhoE, GatilhoD; public short EX, EY, DX, DY; }
    [DllImport("xinput1_4.dll", EntryPoint = "#100")] static extern int LerTudo(int i, ref Estado s); // a versão que inclui o botão Home
    public static volatile bool Acordado, ComPainel;
    public static event Action Home; public static event Action<string> Tecla; // Tecla: só com o painel aberto

    public static void Comecar() => new Thread(Ler) { IsBackground = true, Name = "controle" }.Start();
    static void Ler()
    {
        var antes = new ushort[4]; var procurar = new DateTime[4]; var juntos = new DateTime[4]; var usado = new bool[4]; string direcao = ""; DateTime repete = default;
        while (true)
        {
            if (!Acordado) { Thread.Sleep(800); continue; } bool algum = false; string agora = "";
            for (int i = 0; i < 4; i++)
            {
                if (DateTime.Now < procurar[i]) continue; var s = new Estado(); int r; try { r = LerTudo(i, ref s); } catch { return; } // Windows sem XInput
                if (r != 0) { antes[i] = 0; procurar[i] = DateTime.Now.AddSeconds(2); continue; } algum = true;
                bool Desceu(int b) => (s.Botoes & b) != 0 && (antes[i] & b) == 0;
                if (Desceu(0x0400)) Home?.Invoke();
                if ((s.Botoes & 0x30) == 0x30) { if (juntos[i] == default) juntos[i] = DateTime.Now; else if (!usado[i] && DateTime.Now - juntos[i] > TimeSpan.FromMilliseconds(500)) { usado[i] = true; Home?.Invoke(); } } else { juntos[i] = default; usado[i] = false; }
                if (ComPainel)
                {
                    if (Desceu(0x1000)) Tecla?.Invoke("ok"); if (Desceu(0x2000)) Tecla?.Invoke("voltar");
                    if ((s.Botoes & 1) != 0 || s.EY > 18000) agora = "cima"; else if ((s.Botoes & 2) != 0 || s.EY < -18000) agora = "baixo";
                }
                antes[i] = s.Botoes;
            }
            if (agora != direcao) { direcao = agora; repete = DateTime.Now.AddMilliseconds(420); if (agora != "") Tecla?.Invoke(agora); }
            else if (agora != "" && DateTime.Now > repete) { repete = DateTime.Now.AddMilliseconds(130); Tecla?.Invoke(agora); }
            Thread.Sleep(algum ? 30 : 500);
        }
    }
}
