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
        public async Task<IActionResult> R305()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var descritores = respostas.Select(x => x.Alternativa.Questao.Descritor).Distinct().ToList();
            var escolas = respostas.Select(x => x.Aluno.Turma.Sala.Escola).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r305ViewModel = new R305ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var escolasEtapasViewModel = new List<EscolaEtapaViewModel>();
            var descritoresViewModel = new List<DescritorViewModel>();
            foreach (var escola in escolas)
            {
                foreach (var etapa in etapas)
                {
                    foreach (var descritor in descritores)
                    {
                        var qtdAlunos = contador.Alunos(escolaId: escola.Id);

                        var qtdQuestoes = contador.Questoes(etapaId: etapa.Id, descritorId: descritor.Id);

                        var qtdRespostasCorretas = contador.Corretas(etapaId: etapa.Id, descritorId: descritor.Id);

                        var escolaEtapaViewModel = new EscolaEtapaViewModel
                        {
                            Escola = escola,
                            Etapa = etapa,
                            Descritor = descritor,
                            QtdAlunos = qtdAlunos
                        };
                        escolasEtapasViewModel.Add(escolaEtapaViewModel);

                        var descritorViewModel = new DescritorViewModel
                        {
                            Descritor = descritor,
                            Escola = escola,
                            QtdQuestoes = qtdQuestoes,
                            QtdRespostasCorretas = qtdRespostasCorretas
                        };
                        descritoresViewModel.Add(descritorViewModel);

                        r305ViewModel.ResultadoEscolasEtapasViewModel.Add(new ResultadoEscolaEtapaViewModel
                        {
                            EscolaEtapaViewModel = escolaEtapaViewModel,
                            DescritorViewModel = descritorViewModel
                        });
                    }
                }
            }

            r305ViewModel.EscolasEtapasViewModel = escolasEtapasViewModel;
            r305ViewModel.DescritoresViewModel = descritoresViewModel;

            return View(r305ViewModel);
        }
    }
}