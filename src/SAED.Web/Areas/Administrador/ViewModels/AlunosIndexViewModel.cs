using System.Globalization;
using SAED.Core.Entities;
using System;
using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.ViewModels
{
    // Listagem de alunos paginada no servidor: com milhares de alunos, carregar todos para
    // paginar no navegador deixava a tela lenta.
    public class AlunosIndexViewModel
    {
        public const int TamanhoPagina = 50;

        public List<Aluno> Alunos { get; set; } = new();

        public int? EscolaId { get; set; }
        public int? EtapaId { get; set; }
        public string? Busca { get; set; }
        public int Pagina { get; set; } = 1;
        public int Total { get; set; }
        public int TotalPaginas => Math.Max(1, (int)Math.Ceiling(Total / (double)TamanhoPagina));
        public int Primeiro => Total == 0 ? 0 : (Pagina - 1) * TamanhoPagina + 1;
        public int Ultimo => Math.Min(Pagina * TamanhoPagina, Total);

        // Parâmetros da URL para a página informada, mantendo filtros e busca.
        public Dictionary<string, string> Rota(int pagina)
        {
            var rota = new Dictionary<string, string> { ["pagina"] = pagina.ToString(CultureInfo.InvariantCulture) };
            if (EscolaId.HasValue) rota["escolaId"] = EscolaId.Value.ToString(CultureInfo.InvariantCulture);
            if (EtapaId.HasValue) rota["etapaId"] = EtapaId.Value.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(Busca)) rota["busca"] = Busca;
            return rota;
        }
    }
}
