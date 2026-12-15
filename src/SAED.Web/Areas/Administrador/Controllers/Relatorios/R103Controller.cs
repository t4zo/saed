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
        public async Task<IActionResult> R103()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var disciplinas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema.Disciplina).Distinct().ToList();
            var distritos = respostas.Select(x => x.Aluno.Turma.Sala.Escola.Distrito).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r103ViewModel = new R103ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var distritosEtapasViewModel = new List<DistritoEtapaViewModel>();
            var disciplinasViewModel = new List<DisciplinaViewModel>();
            foreach (var distrito in distritos)
            {
                foreach (var etapa in etapas)
                {
                    foreach (var disciplina in disciplinas)
                    {
                        var qtdAlunos = contador.Alunos(distritoId: distrito.Id);

                        var qtdQuestoes = contador.Questoes(etapaId: etapa.Id, disciplinaId: disciplina.Id);

                        var qtdRespostasCorretas = contador.Corretas(etapaId: etapa.Id, disciplinaId: disciplina.Id);

                        var distritoEtapaViewModel = new DistritoEtapaViewModel
                        {
                            Distrito = distrito,
                            Etapa = etapa,
                            Disciplina = disciplina,
                            QtdAlunos = qtdAlunos
                        };
                        distritosEtapasViewModel.Add(distritoEtapaViewModel);

                        var disciplinaViewModel = new DisciplinaViewModel
                        {
                            Disciplina = disciplina,
                            Distrito = distrito,
                            QtdQuestoes = qtdQuestoes,
                            QtdRespostasCorretas = qtdRespostasCorretas
                        };
                        disciplinasViewModel.Add(disciplinaViewModel);

                        r103ViewModel.ResultadoDistritosEtapasViewModel.Add(new ResultadoDistritoEtapaViewModel
                        {
                            DistritoEtapaViewModel = distritoEtapaViewModel,
                            DisciplinaViewModel = disciplinaViewModel
                        });
                    }
                }
            }

            r103ViewModel.DistritosEtapasViewModel = distritosEtapasViewModel;
            r103ViewModel.DisciplinasViewModel = disciplinasViewModel;

            return View(r103ViewModel);
        }
    }
}