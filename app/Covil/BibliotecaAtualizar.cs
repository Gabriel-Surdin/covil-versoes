// Quando perguntar às lojas o que a conta tem: de 6 em 6 horas, ou pelo botão Atualizar. Nunca com jogo aberto.
using Covil.Lojas;

namespace Covil;

sealed partial class Biblioteca
{
    bool atualizando; DateTime tentou;
    IEnumerable<LojaDireta> ComConta => diretas.Where(d => d.TemConta && d.Conectada);
    bool PodeConferir => comecou && !atualizando && rodando == 0 && rodandoDireta == "" && (SteamConta.Conectada || ComConta.Any());

    void ConferirSePreciso()
    {
        if (!PodeConferir || DateTime.Now - tentou < TimeSpan.FromHours(1)) return; // se falhou, tenta de novo em 1 hora
        var quando = ComConta.Where(d => !d.PrecisaEntrar).Select(d => d.Quando).ToList(); if (SteamConta.Conectada) quando.Add(SteamConta.Quando);
        if (quando.Any(q => !(DateTime.Now - q < TimeSpan.FromHours(6)))) _ = AtualizarTudo(false);
    }

    void MandarAtualizando() => janela.Enviar(new { tipo = "atualizando", sim = atualizando });
    async Task AtualizarTudo(bool pediram)
    {
        if (atualizando) return; atualizando = true; tentou = DateTime.Now; MandarAtualizando();
        var antes = cartoes.Select(c => c.Id).ToHashSet(); var falhou = new List<string>();
        try
        {
            async Task Uma(LojaDireta d) { var q = d.Quando; await Sincronizar(d); if (d.Quando == q && !d.PrecisaEntrar) falhou.Add(d.Nome); }
            var outras = ComConta.Where(d => !d.PrecisaEntrar).ToList().Select(Uma).ToList();
            if (SteamConta.Conectada) { await SteamConta.Entrar(janela, false); if (!SteamConta.Respondeu) falhou.Add("Steam"); }
            await Task.WhenAll(outras); await Ler(); for (int i = 0; i < 50 && (lendo || trazendo > 0); i++) await Task.Delay(200); // espera os nomes dos jogos novos
        }
        catch (Exception e) { Dados.Log("atualizar tudo: " + e.Message); }
        finally { atualizando = false; MandarAtualizando(); }
        var novos = cartoes.Where(c => !antes.Contains(c.Id)).Select(c => c.Nome).Distinct().ToList(); var entrar = ComConta.Where(d => d.PrecisaEntrar).Select(d => d.Nome).Concat(SteamConta.Conectada && SteamConta.PrecisaEntrar ? new[] { "Steam" } : Array.Empty<string>()).ToList();
        Dados.Log("biblioteca conferida: " + novos.Count + " novos" + (falhou.Count > 0 ? ", sem resposta: " + string.Join(", ", falhou) : "") + (entrar.Count > 0 ? ", pediu para entrar: " + string.Join(", ", entrar) : ""));
        if (novos.Count > 0 && antes.Count > 0) { Avisar(novos.Count == 1 ? "Chegou na biblioteca: " + novos[0] : novos.Count + " jogos novos na biblioteca"); }
        else if (!pediram) return;
        else if (entrar.Count > 0) janela.Enviar(new { tipo = "avisar", texto = (entrar.Count == 1 ? entrar[0] + " pediu" : string.Join(" e ", entrar) + " pediram") + " para entrar de novo", leva = "ajustes", parte = "Lojas" });
        else Avisar(falhou.Count > 0 ? "Sem resposta de " + string.Join(" e ", falhou) + ". Tente daqui a pouco" : "Nenhum jogo novo");
    }
}
