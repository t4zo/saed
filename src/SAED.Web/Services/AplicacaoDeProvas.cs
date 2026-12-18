using Microsoft.EntityFrameworkCore;
using SAED.Core.Entities;
using SAED.Persistence.Data;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    // Regras da aplicação da prova usadas pela tela online (Aplicacao/Dashboard) e pela
    // sincronização da aplicação sem internet (Offline): questões do aluno, gravação de cada
    // resposta e conclusão.
    public class AplicacaoDeProvas
    {
        private readonly ApplicationDbContext _context;
        private readonly CodigosDeAcesso _codigos;

        public AplicacaoDeProvas(ApplicationDbContext context, CodigosDeAcesso codigos)
        {
            _context = context;
            _codigos = codigos;
        }

        public enum Conclusao
        {
            Concluida,
            JaConcluida,
            SemRespostas,
        }

        public record ResultadoConclusao(Conclusao Situacao, int Respondidas = 0);

        public Task<bool> FinalizadaAsync(int avaliacaoId, int alunoId) =>
            _context.RespostaAlunos.AnyAsync(x => x.AvaliacaoId == avaliacaoId && x.AlunoId == alunoId);

        // Questões da avaliação para a etapa do aluno. Ordem fixa (questões e alternativas por Id):
        // a letra de cada alternativa não muda quando a prova é retomada em outra sessão.
        public async Task<List<Questao>> QuestoesAsync(int avaliacaoId, int etapaId)
        {
            var questoes = await _context.Questoes
                .AsNoTracking()
                .Include(x => x.Descritor)
                .ThenInclude(x => x.Tema)
                .ThenInclude(x => x.Disciplina)
                .Include(x => x.Alternativas.OrderBy(a => a.Id))
                .Where(x => x.Avaliacoes.Any(y => y.Id == avaliacaoId))
                .Where(x => x.EtapaId == etapaId)
                .OrderBy(x => x.Id)
                .ToListAsync();

            foreach (var questao in questoes)
            {
                questao.ClearReferenceCycle();

                foreach (var alternativa in questao.Alternativas)
                {
                    alternativa.ClearReferenceCycle();
                }
            }

            return questoes;
        }

        // Grava (ou troca) a resposta de uma questão. Quem chama já validou questão e alternativa.
        public async Task GravarAsync(int avaliacaoId, int alunoId, int questaoId, int alternativaId)
        {
            for (var tentativa = 1; ; tentativa++)
            {
                var resposta = await _context.RespostasEmAndamento
                    .FirstOrDefaultAsync(x => x.AvaliacaoId == avaliacaoId && x.AlunoId == alunoId && x.QuestaoId == questaoId);

                if (resposta is null)
                {
                    _context.RespostasEmAndamento.Add(new RespostaEmAndamento
                    {
                        AvaliacaoId = avaliacaoId,
                        AlunoId = alunoId,
                        QuestaoId = questaoId,
                        AlternativaId = alternativaId,
                    });
                }
                else
                {
                    resposta.AlternativaId = alternativaId;
                }

                try
                {
                    await _context.SaveChangesAsync();
                    return;
                }
                catch (DbUpdateException) when (tentativa == 1)
                {
                    // Outra aba gravou a mesma questão ao mesmo tempo: relê e atualiza.
                    _context.ChangeTracker.Clear();
                }
            }
        }

        // Conclui a prova: as respostas em andamento viram definitivas numa única transação, e o
        // código de acesso do aluno para a avaliação deixa de valer. Repetir não duplica nada.
        public async Task<ResultadoConclusao> ConcluirAsync(int avaliacaoId, int alunoId)
        {
            await using var transacao = await _context.Database.BeginTransactionAsync();

            // Trava a linha do aluno até o fim da transação: dois envios simultâneos não passam juntos
            // pela verificação abaixo.
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Alunos\" WHERE \"Id\" = {alunoId} FOR UPDATE");

            if (await FinalizadaAsync(avaliacaoId, alunoId))
            {
                return new ResultadoConclusao(Conclusao.JaConcluida);
            }

            var emAndamento = await _context.RespostasEmAndamento
                .Where(x => x.AvaliacaoId == avaliacaoId && x.AlunoId == alunoId)
                .ToListAsync();

            if (emAndamento.Count == 0)
            {
                return new ResultadoConclusao(Conclusao.SemRespostas);
            }

            _context.RespostaAlunos.AddRange(emAndamento.Select(x => new RespostaAluno
            {
                AvaliacaoId = x.AvaliacaoId,
                AlunoId = x.AlunoId,
                AlternativaId = x.AlternativaId,
            }));
            _context.RespostasEmAndamento.RemoveRange(emAndamento);

            await _context.SaveChangesAsync();
            await transacao.CommitAsync();

            await _codigos.RemoverAsync(avaliacaoId, alunoId);
            return new ResultadoConclusao(Conclusao.Concluida, emAndamento.Count);
        }
    }
}
