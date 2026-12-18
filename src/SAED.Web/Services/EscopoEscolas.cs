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
    // exemplo) só vê e cadastra dados delas: painel, relatórios, alunos, turmas, salas e as listas
    // da seleção. Sem vínculo, ou
    // sendo Superuser, não há restrição: o retorno é null.
    public class EscopoEscolas
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private Task<List<int>?>? _escolas;

        public EscopoEscolas(ApplicationDbContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        public Task<List<int>?> EscolasAsync() => _escolas ??= CarregarAsync();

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

        public async Task<IQueryable<Sala>> FiltrarAsync(IQueryable<Sala> salas)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null ? salas : salas.Where(x => permitidas.Contains(x.EscolaId));
        }

        public async Task<IQueryable<Turma>> FiltrarAsync(IQueryable<Turma> turmas)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null ? turmas : turmas.Where(x => permitidas.Contains(x.Sala.EscolaId));
        }

        // Para as telas de cadastro: o registro (ou o destino de um formulário) está nas escolas do usuário?
        public async Task<bool> PermiteEscolaAsync(int? escolaId)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null || (escolaId is not null && permitidas.Contains(escolaId.Value));
        }

        public async Task<bool> PermiteSalaAsync(int? salaId)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null || await _context.Salas.AnyAsync(x => x.Id == salaId && permitidas.Contains(x.EscolaId));
        }

        public async Task<bool> PermiteTurmaAsync(int? turmaId)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null || await _context.Turmas.AnyAsync(x => x.Id == turmaId && permitidas.Contains(x.Sala.EscolaId));
        }

        public async Task<bool> PermiteAlunoAsync(int? alunoId)
        {
            var permitidas = await EscolasAsync();
            return permitidas is null || await _context.Alunos.AnyAsync(x => x.Id == alunoId && permitidas.Contains(x.Turma.Sala.EscolaId));
        }

        // Usuário restrito a escolas não cria escolas nem mexe em cadastros de toda a rede.
        public async Task<bool> RestritoAsync() => await EscolasAsync() is not null;

        private async Task<List<int>?> CarregarAsync()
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
