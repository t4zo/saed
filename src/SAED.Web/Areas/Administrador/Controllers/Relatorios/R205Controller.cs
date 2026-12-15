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
        public async Task<IActionResult> R205()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var temas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema).Distinct().ToList();
            var escolas = respostas.Select(x => x.Aluno.Turma.Sala.Escola).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r205ViewModel = new R205ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var escolasEtapasViewModel = new List<EscolaEtapaViewModel>();
            var temasViewModel = new List<TemaViewModel>();
            foreach (var escola in escolas)
            {
                foreach (var etapa in etapas)
                {
                    foreach (var tema in temas)
                    {
                        var qtdAlunos = contador.Alunos(escolaId: escola.Id);

                        var qtdQuestoes = contador.Questoes(etapaId: etapa.Id, temaId: tema.Id);

                        var qtdRespostasCorretas = contador.Corretas(etapaId: etapa.Id, temaId: tema.Id);

                        var escolaEtapaViewModel = new EscolaEtapaViewModel
                        {
                            Escola = escola,
                            Etapa = etapa,
                            Tema = tema,
                            QtdAlunos = qtdAlunos
                        };
                        escolasEtapasViewModel.Add(escolaEtapaViewModel);

                        var temaViewModel = new TemaViewModel
                        {
                            Tema = tema,
                            Escola = escola,
                            QtdQuestoes = qtdQuestoes,
                            QtdRespostasCorretas = qtdRespostasCorretas
                        };
                        temasViewModel.Add(temaViewModel);

                        r205ViewModel.ResultadoEscolasEtapasViewModel.Add(new ResultadoEscolaEtapaViewModel
                        {
                            EscolaEtapaViewModel = escolaEtapaViewModel,
                            TemaViewModel = temaViewModel
                        });
                    }
                }
            }

            r205ViewModel.EscolasEtapasViewModel = escolasEtapasViewModel;
            r205ViewModel.TemasViewModel = temasViewModel;

            return View(r205ViewModel);
        }
    }
}