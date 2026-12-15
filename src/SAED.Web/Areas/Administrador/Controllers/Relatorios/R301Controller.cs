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
        public async Task<IActionResult> R301()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var descritores = respostas.Select(x => x.Alternativa.Questao.Descritor).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r301ViewModel = new R301ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var etapasViewModel = new List<EtapaViewModel>();
            var descritoresViewModel = new List<DescritorViewModel>();
            foreach (var etapa in etapas)
            {
                foreach (var descritor in descritores)
                {
                    var qtdAlunos = contador.Alunos(etapaId: etapa.Id);

                    var qtdQuestoes = contador.Questoes(descritorId: descritor.Id);

                    var qtdRespostasCorretas = contador.Corretas(etapaId: etapa.Id, descritorId: descritor.Id);

                    var etapaViewModel = new EtapaViewModel
                    {
                        Etapa = etapa,
                        Descritor = descritor,
                        QtdAlunos = qtdAlunos
                    };
                    etapasViewModel.Add(etapaViewModel);

                    var descritorViewModel = new DescritorViewModel
                    {
                        Descritor = descritor,
                        Etapa = etapa,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    descritoresViewModel.Add(descritorViewModel);

                    r301ViewModel.ResultadoEtapasViewModel.Add(new ResultadoEtapaViewModel
                    {
                        EtapaViewModel = etapaViewModel,
                        DescritorViewModel = descritorViewModel
                    });
                }
            }

            r301ViewModel.EtapasViewModel = etapasViewModel;
            r301ViewModel.DescritoresViewModel = descritoresViewModel;

            return View(r301ViewModel);
        }
    }
}