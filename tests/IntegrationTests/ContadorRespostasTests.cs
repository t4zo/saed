using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.Controllers;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace SAED.IntegrationTests
{
    // O ContadorRespostas substituiu consultas LINQ que os relatórios faziam dentro de laços.
    // Estes testes comparam as duas formas em dados aleatórios, com as mesmas expressões
    // que os controllers antigos usavam.
    public class ContadorRespostasTests
    {
        private readonly List<RespostaAluno> _respostas;
        private readonly ContadorRespostas _contador;

        public ContadorRespostasTests()
        {
            var random = new Random(1234);
            var disciplinas = Enumerable.Range(1, 3).Select(i => new Disciplina { Id = i }).ToList();
            var temas = Enumerable.Range(1, 6).Select(i => new Tema { Id = i, DisciplinaId = disciplinas[i % 3].Id, Disciplina = disciplinas[i % 3] }).ToList();
            var descritores = Enumerable.Range(1, 12).Select(i => new Descritor { Id = i, TemaId = temas[i % 6].Id, Tema = temas[i % 6] }).ToList();
            var questoes = Enumerable.Range(1, 40).Select(i => new Questao { Id = i, DescritorId = descritores[i % 12].Id, Descritor = descritores[i % 12] }).ToList();
            var alternativas = questoes.SelectMany(q => Enumerable.Range(0, 4).Select(a => new Alternativa
            {
                Id = q.Id * 10 + a,
                QuestaoId = q.Id,
                Questao = q,
                Correta = a == 0,
            })).ToList();

            var distritos = Enumerable.Range(1, 3).Select(i => new Distrito(i, "D" + i, default, 0)).ToList();
            var escolas = Enumerable.Range(1, 7).Select(i => new Escola { Id = i, DistritoId = distritos[i % 3].Id, Distrito = distritos[i % 3] }).ToList();
            var etapas = Enumerable.Range(1, 4).Select(i => new Etapa { Id = i }).ToList();
            var alunos = Enumerable.Range(1, 120).Select(i =>
            {
                var escola = escolas[i % 7];
                var etapa = etapas[i % 4];
                var sala = new Sala { Id = escola.Id, EscolaId = escola.Id, Escola = escola };
                var turma = new Turma { Id = escola.Id * 10 + etapa.Id, SalaId = sala.Id, Sala = sala, EtapaId = etapa.Id, Etapa = etapa };
                return new Aluno { Id = i, TurmaId = turma.Id, Turma = turma };
            }).ToList();

            _respostas = new List<RespostaAluno>();
            foreach (var aluno in alunos)
            {
                // cada aluno responde só parte das questões
                foreach (var questao in questoes.Where(_ => random.NextDouble() < 0.6))
                {
                    var alternativa = alternativas[(questao.Id - 1) * 4 + random.Next(4)];
                    _respostas.Add(new RespostaAluno { AlunoId = aluno.Id, Aluno = aluno, AlternativaId = alternativa.Id, Alternativa = alternativa });
                }
            }

            _contador = new ContadorRespostas(_respostas);
        }

        [Fact]
        public void Totais_sem_filtro()
        {
            Assert.Equal(_respostas.Select(x => x.Alternativa.Questao).Distinct().Count(), _contador.Questoes());
            Assert.Equal(_respostas.Select(x => x.Aluno).Distinct().Count(), _contador.Alunos());
            Assert.Equal(_respostas.Select(x => x.Alternativa).Count(x => x.Correta), _contador.Corretas());
        }

        [Fact]
        public void Alunos_por_etapa_distrito_e_escola()
        {
            for (var id = 0; id <= 8; id++)
            {
                Assert.Equal(_respostas.Select(x => x.Aluno).Where(x => x.Turma.EtapaId == id).Distinct().Count(), _contador.Alunos(etapaId: id));
                Assert.Equal(_respostas.Select(x => x.Aluno).Where(x => x.Turma.Sala.Escola.DistritoId == id).Distinct().Count(), _contador.Alunos(distritoId: id));
                Assert.Equal(_respostas.Select(x => x.Aluno).Where(x => x.Turma.Sala.EscolaId == id).Distinct().Count(), _contador.Alunos(escolaId: id));
            }
        }

        [Fact]
        public void Questoes_e_corretas_por_combinacao_de_filtros()
        {
            for (var etapa = 0; etapa <= 5; etapa++)
            {
                for (var disciplina = 0; disciplina <= 4; disciplina++)
                {
                    Assert.Equal(
                        _respostas.Where(x => x.Aluno.Turma.EtapaId == etapa).Where(x => x.Alternativa.Questao.Descritor.Tema.DisciplinaId == disciplina).Select(x => x.Alternativa.Questao).Distinct().Count(),
                        _contador.Questoes(etapaId: etapa, disciplinaId: disciplina));
                    Assert.Equal(
                        _respostas.Where(x => x.Aluno.Turma.EtapaId == etapa).Where(x => x.Alternativa.Questao.Descritor.Tema.DisciplinaId == disciplina).Select(x => x.Alternativa).Count(x => x.Correta),
                        _contador.Corretas(etapaId: etapa, disciplinaId: disciplina));
                }

                for (var tema = 0; tema <= 7; tema++)
                {
                    Assert.Equal(
                        _respostas.Where(x => x.Aluno.Turma.EtapaId == etapa).Where(x => x.Alternativa.Questao.Descritor.TemaId == tema).Select(x => x.Alternativa.Questao).Distinct().Count(),
                        _contador.Questoes(etapaId: etapa, temaId: tema));
                }
            }

            for (var escola = 0; escola <= 8; escola++)
            {
                for (var descritor = 0; descritor <= 13; descritor++)
                {
                    Assert.Equal(
                        _respostas.Where(x => x.Aluno.Turma.Sala.EscolaId == escola).Where(x => x.Alternativa.Questao.DescritorId == descritor).Select(x => x.Alternativa).Count(x => x.Correta),
                        _contador.Corretas(escolaId: escola, descritorId: descritor));
                }
            }

            for (var distrito = 0; distrito <= 4; distrito++)
            {
                for (var tema = 0; tema <= 7; tema++)
                {
                    Assert.Equal(
                        _respostas.Where(x => x.Aluno.Turma.Sala.Escola.DistritoId == distrito).Where(x => x.Alternativa.Questao.Descritor.TemaId == tema).Select(x => x.Alternativa).Count(x => x.Correta),
                        _contador.Corretas(distritoId: distrito, temaId: tema));
                }
            }
        }

        [Fact]
        public void Corretas_por_aluno_e_disciplina()
        {
            foreach (var alunoId in Enumerable.Range(0, 125))
            {
                for (var disciplina = 0; disciplina <= 4; disciplina++)
                {
                    Assert.Equal(
                        _respostas.Where(x => x.AlunoId == alunoId).Where(x => x.Alternativa.Questao.Descritor.Tema.DisciplinaId == disciplina).Select(x => x.Alternativa).Count(x => x.Correta),
                        _contador.Corretas(alunoId: alunoId, disciplinaId: disciplina));
                }
            }
        }
    }
}
