using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SAED.Persistence.Data;
using SAED.Web.Options;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    // Apaga o que passou do prazo de guarda (RetencaoOptions): registros de auditoria antigos,
    // provas abandonadas e códigos de acesso vencidos. Roda pouco depois de subir e a cada 6 horas.
    public class LimpezaDeDados : BackgroundService
    {
        private static readonly TimeSpan Intervalo = TimeSpan.FromHours(6);

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<LimpezaDeDados> _logger;

        public LimpezaDeDados(IServiceScopeFactory scopes, ILogger<LimpezaDeDados> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        public record Resultado(int Auditoria, int ProvasEmAndamento, int Codigos);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                using var timer = new PeriodicTimer(Intervalo);
                do
                {
                    try
                    {
                        using var scope = _scopes.CreateScope();
                        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        var opcoes = scope.ServiceProvider.GetRequiredService<IOptions<RetencaoOptions>>().Value;
                        var resultado = await LimparAsync(context, opcoes, DateTime.UtcNow, stoppingToken);
                        _logger.LogInformation("Limpeza de dados: {Auditoria} registros de auditoria, {ProvasEmAndamento} respostas de provas abandonadas, {Codigos} códigos vencidos",
                            resultado.Auditoria, resultado.ProvasEmAndamento, resultado.Codigos);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogError(ex, "Falha na limpeza de dados");
                    }
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException)
            {
            }
        }

        public static async Task<Resultado> LimparAsync(ApplicationDbContext context, RetencaoOptions opcoes, DateTime agora, CancellationToken cancellationToken = default)
        {
            var auditoria = 0;
            if (opcoes.AuditoriaDias > 0)
            {
                var corte = agora.AddDays(-opcoes.AuditoriaDias);
                auditoria = await context.Auditoria.Where(x => x.Data < corte).ExecuteDeleteAsync(cancellationToken);
            }

            // Prova abandonada: nenhuma resposta do aluno naquela avaliação mudou dentro do prazo.
            var provas = 0;
            if (opcoes.ProvasEmAndamentoDias > 0)
            {
                var corte = agora.AddDays(-opcoes.ProvasEmAndamentoDias);
                provas = await context.RespostasEmAndamento
                    .Where(x => !context.RespostasEmAndamento.Any(y => y.AlunoId == x.AlunoId && y.AvaliacaoId == x.AvaliacaoId
                        && EF.Property<DateTime>(y, "UpdatedDate") >= corte))
                    .ExecuteDeleteAsync(cancellationToken);
            }

            var codigos = 0;
            if (opcoes.CodigosVencidosDias > 0)
            {
                var corte = agora.AddDays(-opcoes.CodigosVencidosDias);
                codigos = await context.CodigosAcesso.Where(x => x.ValidoAte < corte).ExecuteDeleteAsync(cancellationToken);
            }

            return new Resultado(auditoria, provas, codigos);
        }
    }
}
