using SAED.Core.Entities;
using System.Collections.Generic;

namespace SAED.Web.Areas.Administrador.Controllers
{
    // Contagens usadas pelos relatórios: alunos distintos, questões distintas, respostas e
    // respostas corretas, filtradas por qualquer combinação de aluno, etapa, distrito, escola,
    // disciplina, tema e descritor.
    //
    // Antes, cada contagem percorria todas as respostas da avaliação dentro de laços
    // aninhados (escolas × etapas × disciplinas...), o que cresce de forma quadrática.
    // Aqui, na primeira contagem com um conjunto de filtros, as respostas são agrupadas
    // em uma única passada por esses filtros; as demais contagens só consultam o grupo.
    // O resultado é idêntico ao das consultas LINQ originais.
    public sealed class ContadorRespostas
    {
        private const int Aluno = 1 << 0;
        private const int Etapa = 1 << 1;
        private const int Distrito = 1 << 2;
        private const int Escola = 1 << 3;
        private const int Disciplina = 1 << 4;
        private const int Tema = 1 << 5;
        private const int Descritor = 1 << 6;

        private readonly IReadOnlyList<RespostaAluno> _respostas;
        private readonly Dictionary<int, Dictionary<Chave, Grupo>> _gruposPorFiltro = new();

        public ContadorRespostas(IReadOnlyList<RespostaAluno> respostas)
        {
            _respostas = respostas;
        }

        public int Alunos(int? alunoId = null, int? etapaId = null, int? distritoId = null, int? escolaId = null,
            int? disciplinaId = null, int? temaId = null, int? descritorId = null)
        {
            return Buscar(alunoId, etapaId, distritoId, escolaId, disciplinaId, temaId, descritorId)?.Alunos.Count ?? 0;
        }

        public int Questoes(int? alunoId = null, int? etapaId = null, int? distritoId = null, int? escolaId = null,
            int? disciplinaId = null, int? temaId = null, int? descritorId = null)
        {
            return Buscar(alunoId, etapaId, distritoId, escolaId, disciplinaId, temaId, descritorId)?.Questoes.Count ?? 0;
        }

        public int Respostas(int? alunoId = null, int? etapaId = null, int? distritoId = null, int? escolaId = null,
            int? disciplinaId = null, int? temaId = null, int? descritorId = null)
        {
            return Buscar(alunoId, etapaId, distritoId, escolaId, disciplinaId, temaId, descritorId)?.Respostas ?? 0;
        }

        public int Corretas(int? alunoId = null, int? etapaId = null, int? distritoId = null, int? escolaId = null,
            int? disciplinaId = null, int? temaId = null, int? descritorId = null)
        {
            return Buscar(alunoId, etapaId, distritoId, escolaId, disciplinaId, temaId, descritorId)?.Corretas ?? 0;
        }

        private Grupo? Buscar(int? alunoId, int? etapaId, int? distritoId, int? escolaId,
            int? disciplinaId, int? temaId, int? descritorId)
        {
            var filtros = (alunoId.HasValue ? Aluno : 0)
                | (etapaId.HasValue ? Etapa : 0)
                | (distritoId.HasValue ? Distrito : 0)
                | (escolaId.HasValue ? Escola : 0)
                | (disciplinaId.HasValue ? Disciplina : 0)
                | (temaId.HasValue ? Tema : 0)
                | (descritorId.HasValue ? Descritor : 0);

            if (!_gruposPorFiltro.TryGetValue(filtros, out var grupos))
            {
                grupos = Agrupar(filtros);
                _gruposPorFiltro[filtros] = grupos;
            }

            var chave = new Chave(alunoId ?? 0, etapaId ?? 0, distritoId ?? 0, escolaId ?? 0,
                disciplinaId ?? 0, temaId ?? 0, descritorId ?? 0);
            return grupos.TryGetValue(chave, out var grupo) ? grupo : null;
        }

        private Dictionary<Chave, Grupo> Agrupar(int filtros)
        {
            var grupos = new Dictionary<Chave, Grupo>();
            foreach (var resposta in _respostas)
            {
                var turma = resposta.Aluno.Turma;
                var questao = resposta.Alternativa.Questao;

                var chave = new Chave(
                    (filtros & Aluno) != 0 ? resposta.AlunoId : 0,
                    (filtros & Etapa) != 0 ? turma.EtapaId : 0,
                    (filtros & Distrito) != 0 ? turma.Sala.Escola.DistritoId : 0,
                    (filtros & Escola) != 0 ? turma.Sala.EscolaId : 0,
                    (filtros & Disciplina) != 0 ? questao.Descritor.Tema.DisciplinaId : 0,
                    (filtros & Tema) != 0 ? questao.Descritor.TemaId : 0,
                    (filtros & Descritor) != 0 ? questao.DescritorId : 0);

                if (!grupos.TryGetValue(chave, out var grupo))
                {
                    grupo = new Grupo();
                    grupos[chave] = grupo;
                }

                grupo.Respostas++;
                grupo.Alunos.Add(resposta.AlunoId);
                grupo.Questoes.Add(questao.Id);
                if (resposta.Alternativa.Correta)
                {
                    grupo.Corretas++;
                }
            }

            return grupos;
        }

        private readonly record struct Chave(int AlunoId, int EtapaId, int DistritoId, int EscolaId,
            int DisciplinaId, int TemaId, int DescritorId);

        private sealed class Grupo
        {
            public HashSet<int> Alunos { get; } = new();
            public HashSet<int> Questoes { get; } = new();
            public int Respostas { get; set; }
            public int Corretas { get; set; }
        }
    }
}
