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
        public async Task<IActionResult> R201()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var temas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r201ViewModel = new R201ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var etapasViewModel = new List<EtapaViewModel>();
            var temasViewModel = new List<TemaViewModel>();
            foreach (var etapa in etapas)
            {
                foreach (var tema in temas)
                {
                    var qtdAlunos = contador.Alunos(etapaId: etapa.Id);

                    var qtdQuestoes = contador.Questoes(temaId: tema.Id);

                    var qtdRespostasCorretas = contador.Corretas(etapaId: etapa.Id, temaId: tema.Id);

                    var etapaViewModel = new EtapaViewModel
                    {
                        Etapa = etapa,
                        Tema = tema,
                        QtdAlunos = qtdAlunos
                    };
                    etapasViewModel.Add(etapaViewModel);

                    var temaViewModel = new TemaViewModel
                    {
                        Tema = tema,
                        Etapa = etapa,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    temasViewModel.Add(temaViewModel);

                    r201ViewModel.ResultadoEtapasViewModel.Add(new ResultadoEtapaViewModel
                    {
                        EtapaViewModel = etapaViewModel,
                        TemaViewModel = temaViewModel
                    });
                }
            }

            r201ViewModel.EtapasViewModel = etapasViewModel;
            r201ViewModel.TemasViewModel = temasViewModel;

            return View(r201ViewModel);
        }
    }
}