using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    public partial class RelatoriosController
    {
        [RequerSelecao]
        public async Task<IActionResult> R101()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var disciplinas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema.Disciplina).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r101ViewModel = new R101ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var etapasViewModel = new List<EtapaViewModel>();
            var disciplinasViewModel = new List<DisciplinaViewModel>();
            foreach (var etapa in etapas)
            {
                foreach (var disciplina in disciplinas)
                {
                    var qtdAlunos = contador.Alunos(etapaId: etapa.Id);

                    var qtdQuestoes = contador.Questoes(disciplinaId: disciplina.Id);

                    var qtdRespostasCorretas = contador.Corretas(etapaId: etapa.Id, disciplinaId: disciplina.Id);

                    var etapaViewModel = new EtapaViewModel
                    {
                        Etapa = etapa,
                        Disciplina = disciplina,
                        QtdAlunos = qtdAlunos
                    };
                    etapasViewModel.Add(etapaViewModel);

                    var disciplinaViewModel = new DisciplinaViewModel
                    {
                        Disciplina = disciplina,
                        Etapa = etapa,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    disciplinasViewModel.Add(disciplinaViewModel);

                    r101ViewModel.ResultadoEtapasViewModel.Add(new ResultadoEtapaViewModel
                    {
                        EtapaViewModel = etapaViewModel,
                        DisciplinaViewModel = disciplinaViewModel
                    });
                }
            }

            r101ViewModel.EtapasViewModel = etapasViewModel;
            r101ViewModel.DisciplinasViewModel = disciplinasViewModel;

            return View(r101ViewModel);
        }
    }
}