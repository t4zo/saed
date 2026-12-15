using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.Controllers;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace SAED.IntegrationTests
{
    // Números exatos dos relatórios em um cenário pequeno, calculado à mão.
    //
    // Escola A (distrito Sede): Ana (1º Ano) e Bruno (2º Ano). Escola B (distrito Rural): Carla (1º Ano).
    // Português: questões 1 e 2 (tema 1, descritor 1). Matemática: questão 3 (tema 2, descritor 2).
    //
    //          Q1 (Port)  Q2 (Port)  Q3 (Mat)
    // Ana      certa      errada     certa
    // Bruno    certa      certa      -
    // Carla    errada     -          errada
    public class MontadorRelatorioTests
    {
        private readonly List<RespostaAluno> _respostas = new();

        public MontadorRelatorioTests()
        {
            var portugues = new Disciplina { Id = 1, Nome = "Português" };
            var matematica = new Disciplina { Id = 2, Nome = "Matemática" };
            var tema1 = new Tema { Id = 1, Nome = "Leitura", DisciplinaId = 1, Disciplina = portugues };
            var tema2 = new Tema { Id = 2, Nome = "Números", DisciplinaId = 2, Disciplina = matematica };
            var descritor1 = new Descritor { Id = 1, Nome = "D01", TemaId = 1, Tema = tema1 };
            var descritor2 = new Descritor { Id = 2, Nome = "D02", TemaId = 2, Tema = tema2 };
            var q1 = new Questao { Id = 1, DescritorId = 1, Descritor = descritor1 };
            var q2 = new Questao { Id = 2, DescritorId = 1, Descritor = descritor1 };
            var q3 = new Questao { Id = 3, DescritorId = 2, Descritor = descritor2 };

            var sede = new Distrito(1, "Sede", default, 0);
            var rural = new Distrito(2, "Rural", default, 0);
            var escolaA = new Escola { Id = 1, Nome = "Escola A", DistritoId = 1, Distrito = sede };
            var escolaB = new Escola { Id = 2, Nome = "Escola B", DistritoId = 2, Distrito = rural };
            var ano1 = new Etapa { Id = 1, Nome = "1º Ano" };
            var ano2 = new Etapa { Id = 2, Nome = "2º Ano" };

            var ana = NovoAluno(1, "Ana", escolaA, ano1);
            var bruno = NovoAluno(2, "Bruno", escolaA, ano2);
            var carla = NovoAluno(3, "Carla", escolaB, ano1);

            Responder(ana, q1, true);
            Responder(ana, q2, false);
            Responder(ana, q3, true);
            Responder(bruno, q1, true);
            Responder(bruno, q2, true);
            Responder(carla, q1, false);
            Responder(carla, q3, false);
        }

        [Fact]
        public void Municipio_por_disciplina_divide_acertos_pelas_respostas_dadas()
        {
            var relatorio = Montar(MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Municipio);

            Assert.Equal(3, relatorio.QtdTotalQuestoes);
            Assert.Equal(3, relatorio.QtdAlunos);
            Assert.True(relatorio.MostrarQtdAlunos);
            Assert.Equal(new[] { new ItemMedida("Português", 2), new ItemMedida("Matemática", 1) }, relatorio.Itens);
            Assert.Equal(new[] { "Disciplina" }, relatorio.ColunasIdentificacao);
            Assert.Equal(new[] { "Taxa de Acerto" }, relatorio.ColunasTaxa);

            var secao = Assert.Single(relatorio.Secoes);
            Assert.Null(secao.Titulo);
            Assert.Equal(new[] { "Português", "Matemática" }, secao.Linhas.Select(x => x.Identificacao.Single()));
            Assert.Equal(new double?[] { 60, 50 }, secao.Linhas.Select(x => x.Taxas.Single()));
        }

        [Fact]
        public void Escola_por_disciplina_usa_so_as_respostas_da_escola()
        {
            var relatorio = Montar(MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Escola);

            Assert.Equal(new[] { "Escola", "Alunos" }, relatorio.ColunasIdentificacao);
            Assert.Equal(new[] { "Português", "Matemática" }, relatorio.ColunasTaxa);

            var linhas = Assert.Single(relatorio.Secoes).Linhas;
            Assert.Equal(new[] { "Escola A", "2" }, linhas[0].Identificacao);
            Assert.Equal(new double?[] { 75, 100 }, linhas[0].Taxas);
            Assert.Equal(new[] { "Escola B", "1" }, linhas[1].Identificacao);
            Assert.Equal(new double?[] { 0, 0 }, linhas[1].Taxas);
        }

        [Fact]
        public void Distrito_por_disciplina()
        {
            var linhas = Assert.Single(Montar(MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Distrito).Secoes).Linhas;

            Assert.Equal(new[] { "Rural", "1" }, linhas[0].Identificacao);
            Assert.Equal(new double?[] { 0, 0 }, linhas[0].Taxas);
            Assert.Equal(new[] { "Sede", "2" }, linhas[1].Identificacao);
            Assert.Equal(new double?[] { 75, 100 }, linhas[1].Taxas);
        }

        [Fact]
        public void Escola_e_etapa_tem_uma_secao_por_escola_e_mostra_traco_sem_respostas()
        {
            var relatorio = Montar(MedidaRelatorio.Disciplina, AgrupamentoRelatorio.EscolaEtapa);

            Assert.Equal(new[] { "Escola A", "Escola B" }, relatorio.Secoes.Select(x => x.Titulo));
            Assert.Equal(new[] { "Etapa", "Alunos" }, relatorio.ColunasIdentificacao);

            var escolaA = relatorio.Secoes[0].Linhas;
            Assert.Equal(new[] { "1º Ano", "1" }, escolaA[0].Identificacao);
            Assert.Equal(new double?[] { 50, 100 }, escolaA[0].Taxas);
            Assert.Equal(new[] { "2º Ano", "1" }, escolaA[1].Identificacao);
            Assert.Equal(new double?[] { 100, null }, escolaA[1].Taxas);

            var escolaB = Assert.Single(relatorio.Secoes[1].Linhas);
            Assert.Equal(new[] { "1º Ano", "1" }, escolaB.Identificacao);
            Assert.Equal(new double?[] { 0, 0 }, escolaB.Taxas);
        }

        [Fact]
        public void Por_aluno_tem_uma_linha_por_aluno()
        {
            var relatorio = Montar(MedidaRelatorio.Disciplina, AgrupamentoRelatorio.EscolaAluno);

            Assert.Equal(new[] { "Etapa", "Aluno" }, relatorio.ColunasIdentificacao);
            var escolaA = relatorio.Secoes[0].Linhas;
            Assert.Equal(2, escolaA.Count);
            Assert.Equal(new[] { "1º Ano", "Ana" }, escolaA[0].Identificacao);
            Assert.Equal(new double?[] { 50, 100 }, escolaA[0].Taxas);
            Assert.Equal(new[] { "2º Ano", "Bruno" }, escolaA[1].Identificacao);
            Assert.Equal(new double?[] { 100, null }, escolaA[1].Taxas);
            Assert.Equal(new[] { "1º Ano", "Carla" }, Assert.Single(relatorio.Secoes[1].Linhas).Identificacao);
        }

        [Fact]
        public void Etapa_por_tema_arredonda_e_omite_temas_sem_respostas()
        {
            var relatorio = Montar(MedidaRelatorio.Tema, AgrupamentoRelatorio.Etapa);

            Assert.Equal(new[] { "Etapa", "Tema" }, relatorio.ColunasIdentificacao);
            var linhas = Assert.Single(relatorio.Secoes).Linhas;
            Assert.Equal(3, linhas.Count);
            Assert.Equal(new[] { "1º Ano", "Leitura" }, linhas[0].Identificacao);
            Assert.Equal(33.3, linhas[0].Taxas.Single());
            Assert.Equal(new[] { "1º Ano", "Números" }, linhas[1].Identificacao);
            Assert.Equal(50, linhas[1].Taxas.Single());
            Assert.Equal(new[] { "2º Ano", "Leitura" }, linhas[2].Identificacao);
            Assert.Equal(100, linhas[2].Taxas.Single());
        }

        [Fact]
        public void Distrito_e_etapa_por_descritor()
        {
            var relatorio = Montar(MedidaRelatorio.Descritor, AgrupamentoRelatorio.DistritoEtapa);

            Assert.Equal(new[] { "Rural", "Sede" }, relatorio.Secoes.Select(x => x.Titulo));
            Assert.Equal(new[] { "Etapa", "Descritor" }, relatorio.ColunasIdentificacao);
            Assert.Equal(new[] { new ItemMedida("D01", 2), new ItemMedida("D02", 1) }, relatorio.Itens);

            var sede = relatorio.Secoes[1].Linhas;
            Assert.Equal(new[] { "1º Ano|D01|50", "1º Ano|D02|100", "2º Ano|D01|100" },
                sede.Select(x => string.Join("|", x.Identificacao) + "|" + x.Taxas.Single()));
        }

        [Fact]
        public void Avaliacao_sem_respostas_gera_relatorio_vazio()
        {
            var relatorio = MontadorRelatorio.Montar("104", "Consolidado por Escola", MedidaRelatorio.Disciplina,
                AgrupamentoRelatorio.Escola, new List<RespostaAluno>());

            Assert.Equal(0, relatorio.QtdTotalQuestoes);
            Assert.Empty(relatorio.Itens);
            Assert.Empty(relatorio.Secoes);
        }

        private RelatorioViewModel Montar(MedidaRelatorio medida, AgrupamentoRelatorio agrupamento)
        {
            return MontadorRelatorio.Montar("000", "Teste", medida, agrupamento, _respostas);
        }

        private static Aluno NovoAluno(int id, string nome, Escola escola, Etapa etapa)
        {
            var sala = new Sala { Id = escola.Id, EscolaId = escola.Id, Escola = escola };
            var turma = new Turma { Id = escola.Id * 10 + etapa.Id, SalaId = sala.Id, Sala = sala, EtapaId = etapa.Id, Etapa = etapa };
            return new Aluno { Id = id, Nome = nome, TurmaId = turma.Id, Turma = turma };
        }

        private void Responder(Aluno aluno, Questao questao, bool correta)
        {
            var alternativa = new Alternativa { Id = questao.Id * 10 + (correta ? 0 : 1), QuestaoId = questao.Id, Questao = questao, Correta = correta };
            _respostas.Add(new RespostaAluno { AlunoId = aluno.Id, Aluno = aluno, AlternativaId = alternativa.Id, Alternativa = alternativa });
        }
    }
}
