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
        public async Task<IActionResult> R106()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var disciplinas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema.Disciplina).Distinct().ToList();
            var escolas = respostas.Select(x => x.Aluno.Turma.Sala.Escola).Distinct().ToList();
            var etapas = respostas.Select(x => x.Aluno.Turma.Etapa).Distinct().ToList();
            var alunos = respostas.Select(x => x.Aluno).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r106ViewModel = new R106ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var alunosViewModel = new List<AlunoViewModel>();
            var disciplinasViewModel = new List<DisciplinaViewModel>();
            foreach (var escola in escolas)
            {
                foreach (var etapa in etapas)
                {
                    foreach (var aluno in alunos)
                    {
                        foreach (var disciplina in disciplinas)
                        {
                            var qtdQuestoes = contador.Questoes(etapaId: etapa.Id, disciplinaId: disciplina.Id);

                            var qtdRespostasCorretas = contador.Corretas(alunoId: aluno.Id, disciplinaId: disciplina.Id);

                            var alunoViewModel = new AlunoViewModel
                            {
                                Escola = escola,
                                Etapa = etapa,
                                Aluno = aluno,
                                Disciplina = disciplina
                            };
                            alunosViewModel.Add(alunoViewModel);

                            var disciplinaViewModel = new DisciplinaViewModel
                            {
                                Disciplina = disciplina,
                                Escola = escola,
                                Etapa = etapa,
                                Aluno = aluno,
                                QtdQuestoes = qtdQuestoes,
                                QtdRespostasCorretas = qtdRespostasCorretas
                            };
                            disciplinasViewModel.Add(disciplinaViewModel);

                            r106ViewModel.ResultadoAlunosViewModel.Add(new ResultadoAlunoViewModel
                            {
                                AlunoViewModel = alunoViewModel,
                                DisciplinaViewModel = disciplinaViewModel
                            });
                        }
                    }
                }
            }

            r106ViewModel.AlunosViewModel = alunosViewModel.OrderBy(x => x.Aluno.Nome).ToList();
            r106ViewModel.DisciplinasViewModel = disciplinasViewModel;

            return View(r106ViewModel);
        }
    }
}