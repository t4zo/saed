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
        public async Task<IActionResult> R203()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var temas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema).Distinct().ToList();
            var distritos = respostas.Select(x => x.Aluno.Turma.Sala.Escola.Distrito).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r203ViewModel = new R203ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var distritosEtapasViewModel = new List<DistritoEtapaViewModel>();
            var temasViewModel = new List<TemaViewModel>();
            foreach (var distrito in distritos)
            {
                foreach (var etapa in etapas)
                {
                    foreach (var tema in temas)
                    {
                        var qtdAlunos = contador.Alunos(distritoId: distrito.Id);

                        var qtdQuestoes = contador.Questoes(etapaId: etapa.Id, temaId: tema.Id);

                        var qtdRespostasCorretas = contador.Corretas(etapaId: etapa.Id, temaId: tema.Id);

                        var distritoEtapaViewModel = new DistritoEtapaViewModel
                        {
                            Distrito = distrito,
                            Etapa = etapa,
                            Tema = tema,
                            QtdAlunos = qtdAlunos
                        };
                        distritosEtapasViewModel.Add(distritoEtapaViewModel);

                        var temaViewModel = new TemaViewModel
                        {
                            Tema = tema,
                            Distrito = distrito,
                            QtdQuestoes = qtdQuestoes,
                            QtdRespostasCorretas = qtdRespostasCorretas
                        };
                        temasViewModel.Add(temaViewModel);

                        r203ViewModel.ResultadoDistritosEtapasViewModel.Add(new ResultadoDistritoEtapaViewModel
                        {
                            DistritoEtapaViewModel = distritoEtapaViewModel,
                            TemaViewModel = temaViewModel
                        });
                    }
                }
            }

            r203ViewModel.DistritosEtapasViewModel = distritosEtapasViewModel;
            r203ViewModel.TemasViewModel = temasViewModel;

            return View(r203ViewModel);
        }
    }
}