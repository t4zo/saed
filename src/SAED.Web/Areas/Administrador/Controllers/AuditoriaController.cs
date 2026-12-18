using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Persistence.Data;
using SAED.Web.Areas.Administrador.ViewModels;
using SAED.Web.Extensions;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    // Quem criou, alterou ou removeu o quê, e quando. Só leitura.
    [Area(AuthorizationConstants.Areas.Administrador)]
    [Authorize(AuthorizationConstants.Permissions.Auditoria.View)]
    public class AuditoriaController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AuditoriaController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(AuditoriaViewModel filtro)
        {
            filtro.Pagina = Math.Max(1, filtro.Pagina);
            var consulta = _context.Auditoria.AsNoTracking();

            if (filtro.De is { } de)
            {
                var inicio = de.InicioDoDiaEmUtc();
                consulta = consulta.Where(x => x.Data >= inicio);
            }

            if (filtro.Ate is { } ate)
            {
                var fim = ate.AddDays(1).InicioDoDiaEmUtc();
                consulta = consulta.Where(x => x.Data < fim);
            }

            if (!string.IsNullOrWhiteSpace(filtro.Usuario))
            {
                var usuario = filtro.Usuario.Trim();
                consulta = consulta.Where(x => EF.Functions.ILike(x.Usuario, $"%{usuario}%"));
            }

            if (!string.IsNullOrWhiteSpace(filtro.Entidade))
            {
                consulta = consulta.Where(x => x.Entidade == filtro.Entidade);
            }

            if (!string.IsNullOrWhiteSpace(filtro.Acao))
            {
                consulta = consulta.Where(x => x.Acao == filtro.Acao);
            }

            if (!string.IsNullOrWhiteSpace(filtro.Chave))
            {
                consulta = consulta.Where(x => x.Chave == filtro.Chave.Trim());
            }

            // Uma linha a mais diz se existe próxima página, sem contar a tabela toda.
            var registros = await consulta
                .OrderByDescending(x => x.Id)
                .Skip((filtro.Pagina - 1) * AuditoriaViewModel.TamanhoPagina)
                .Take(AuditoriaViewModel.TamanhoPagina + 1)
                .ToListAsync();

            filtro.TemProxima = registros.Count > AuditoriaViewModel.TamanhoPagina;
            filtro.Registros = registros.Take(AuditoriaViewModel.TamanhoPagina).ToList();
            filtro.Entidades = await _context.Auditoria.Select(x => x.Entidade).Distinct().OrderBy(x => x).ToListAsync();

            return View(filtro);
        }
    }
}
