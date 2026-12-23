// O Covil fica aberto junto com o jogo e não pode competir com ele.
// Sem a janela na frente, os processos do WebView2 vão para prioridade baixa e modo econômico do Windows (EcoQoS).
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace Covil;

static class Leve
{
    [StructLayout(LayoutKind.Sequential)] struct Economia { public uint Versao, Controle, Estado; }
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr p, int classe, ref Economia e, int tam);

    public static void Aplicar(CoreWebView2Environment env, bool naFrente)
    {
        if (env == null) return;
        try
        {
            foreach (var i in env.GetProcessInfos())
            {
                try
                {
                    using var p = Process.GetProcessById(i.ProcessId);
                    p.PriorityClass = naFrente ? ProcessPriorityClass.Normal : ProcessPriorityClass.BelowNormal;
                    var e = new Economia { Versao = 1, Controle = naFrente ? 0u : 1u, Estado = naFrente ? 0u : 1u };
                    SetProcessInformation(p.Handle, 4, ref e, Marshal.SizeOf<Economia>());
                }
                catch { } // processo que acabou de fechar ou protegido
            }
        }
        catch (Exception e) { Dados.Log("modo leve: " + e.Message); }
    }
}
