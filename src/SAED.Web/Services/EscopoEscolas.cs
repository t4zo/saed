using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    // As escolas que o usuário logado pode ver. Um usuário vinculado a escolas (o diretor, por
    // exemplo) só vê dados delas no painel, nos relatórios e na lista de alunos. Sem vínculo, ou
    // sendo Superuser, não há restrição: o retorno é null.
    public class EscopoEscolas
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private Task<List<int>> _escolas;

        public EscopoEscolas(ApplicationDbContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        public Task<List<int>> EscolasAsync() => _escolas ??= CarregarAsync();

        public async Task<IQueryable<Escola>> FiltrarAsync(IQueryable<Escola> escolas)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null ? escolas : escolas.Where(x => permitidas.Contains(x.Id));
        }

        public async Task<IQueryable<Aluno>> FiltrarAsync(IQueryable<Aluno> alunos)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null ? alunos : alunos.Where(x => permitidas.Contains(x.Turma.Sala.EscolaId));
        }

        public async Task<IQueryable<RespostaAluno>> FiltrarAsync(IQueryable<RespostaAluno> respostas)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null ? respostas : respostas.Where(x => permitidas.Contains(x.Aluno.Turma.Sala.EscolaId));
        }

        private async Task<List<int>> CarregarAsync()
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true || user.IsInRole(AuthorizationConstants.Roles.Superuser)
                || !int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                return null;
            }

            var escolas = await _context.UsuariosEscolas
                .AsNoTracking()
                .Where(x => x.UserId == userId)
                .Select(x => x.EscolaId)
                .ToListAsync();

            return escolas.Count == 0 ? null : escolas;
        }
    }
}
