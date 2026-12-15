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
        public async Task<IActionResult> R303()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var descritores = respostas.Select(x => x.Alternativa.Questao.Descritor).Distinct().ToList();
            var distritos = respostas.Select(x => x.Aluno.Turma.Sala.Escola.Distrito).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r303ViewModel = new R303ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var distritosEtapasViewModel = new List<DistritoEtapaViewModel>();
            var descritoresViewModel = new List<DescritorViewModel>();
            foreach (var distrito in distritos)
            {
                foreach (var etapa in etapas)
                {
                    foreach (var descritor in descritores)
                    {
                        var qtdAlunos = contador.Alunos(distritoId: distrito.Id);

                        var qtdQuestoes = contador.Questoes(etapaId: etapa.Id, descritorId: descritor.Id);

                        var qtdRespostasCorretas = contador.Corretas(etapaId: etapa.Id, descritorId: descritor.Id);

                        var distritoEtapaViewModel = new DistritoEtapaViewModel
                        {
                            Distrito = distrito,
                            Etapa = etapa,
                            Descritor = descritor,
                            QtdAlunos = qtdAlunos
                        };
                        distritosEtapasViewModel.Add(distritoEtapaViewModel);

                        var descritorViewModel = new DescritorViewModel
                        {
                            Descritor = descritor,
                            Distrito = distrito,
                            QtdQuestoes = qtdQuestoes,
                            QtdRespostasCorretas = qtdRespostasCorretas
                        };
                        descritoresViewModel.Add(descritorViewModel);

                        r303ViewModel.ResultadoDistritosEtapasViewModel.Add(new ResultadoDistritoEtapaViewModel
                        {
                            DistritoEtapaViewModel = distritoEtapaViewModel,
                            DescritorViewModel = descritorViewModel
                        });
                    }
                }
            }

            r303ViewModel.DistritosEtapasViewModel = distritosEtapasViewModel;
            r303ViewModel.DescritoresViewModel = descritoresViewModel;

            return View(r303ViewModel);
        }
    }
}