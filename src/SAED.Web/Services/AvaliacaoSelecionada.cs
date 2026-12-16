using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using SAED.Web.Extensions;
using System;
using System.Globalization;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    // A avaliação em uso. Na área administrativa ela vem do endereço
    // (/administrador/avaliacao/{avaliacaoId}/...): cada aba pode ficar numa avaliação, e o link
    // copiado abre a mesma tela. Sem o id no endereço, vale a escolhida em /avaliacoes (sessão).
    public class AvaliacaoSelecionada
    {
        public const string ChaveRota = "avaliacaoId";

        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ApplicationDbContext _context;
        private Task<Avaliacao?>? _avaliacao;

        public AvaliacaoSelecionada(IHttpContextAccessor httpContextAccessor, ApplicationDbContext context)
        {
            _httpContextAccessor = httpContextAccessor;
            _context = context;
        }

        // Id vindo do endereço; null se a rota não tem (ou não é um número).
        public int? IdDaRota()
        {
            var valor = _httpContextAccessor.HttpContext?.GetRouteValue(ChaveRota)?.ToString();
            return int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
        }

        public Task<Avaliacao?> ObterAsync() => _avaliacao ??= CarregarAsync();

        public async Task<Avaliacao> ExigirAsync() =>
            await ObterAsync() ?? throw new InvalidOperationException("Nenhuma avaliação selecionada.");

        private async Task<Avaliacao?> CarregarAsync()
        {
            var id = IdDaRota();
            if (id is not null)
            {
                // Id inexistente no endereço não cai na sessão: a tela mostraria outra avaliação.
                return await _context.Avaliacoes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            }

            var http = _httpContextAccessor.HttpContext;
            if (http is null)
            {
                return null;
            }

            await http.Session.LoadAsync();
            return http.Session.Get<Avaliacao>(SessionConstants.Avaliacao);
        }
    }

    public static class AvaliacaoSelecionadaExtensions
    {
        public static Task<Avaliacao> AvaliacaoSelecionadaAsync(this HttpContext http) =>
            http.RequestServices.GetRequiredService<AvaliacaoSelecionada>().ExigirAsync();
    }
}
