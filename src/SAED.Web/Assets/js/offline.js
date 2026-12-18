// Aplicação sem internet (/aplicador/offline/). A turma baixada e as respostas ficam no
// IndexedDB deste navegador; a página é guardada pelo service worker (sw.js).
//
// Banco "saed-offline":
//   pacotes: { chave: "avaliacao-turma", avaliacao, turma, questoes, alunos, baixadoEm }
//   provas:  { chave: "avaliacao-aluno", pacote, avaliacaoId, alunoId, respostas: { questaoId: alternativaId },
//              concluida, enviada, pendente, erro }
// "pendente" marca o que ainda precisa ir para o servidor; "enviada", a prova concluída lá.
import Quill from "quill";

const raiz = document.getElementById("offline");
const $ = (id) => document.getElementById(id);

// ---------- IndexedDB ----------

let banco;
function abrirBanco() {
    banco ??= new Promise((ok, erro) => {
        const pedido = indexedDB.open("saed-offline", 1);
        pedido.onupgradeneeded = () => {
            pedido.result.createObjectStore("pacotes", { keyPath: "chave" });
            pedido.result.createObjectStore("provas", { keyPath: "chave" });
        };
        pedido.onsuccess = () => ok(pedido.result);
        pedido.onerror = () => erro(pedido.error);
    });
    return banco;
}

async function operar(loja, modo, acao) {
    const db = await abrirBanco();
    return new Promise((ok, erro) => {
        const transacao = db.transaction(loja, modo);
        const pedido = acao(transacao.objectStore(loja));
        transacao.oncomplete = () => ok(pedido?.result);
        transacao.onerror = () => erro(transacao.error);
        transacao.onabort = () => erro(transacao.error);
    });
}

const obter = (loja, chave) => operar(loja, "readonly", (s) => s.get(chave));
const todos = (loja) => operar(loja, "readonly", (s) => s.getAll());
const gravar = (loja, valor) => operar(loja, "readwrite", (s) => s.put(valor));
const apagar = (loja, chave) => operar(loja, "readwrite", (s) => s.delete(chave));

// ---------- Avisos ----------

function avisar(mensagem, status = "primary") {
    if (window.UIkit) {
        window.UIkit.notification({ message: mensagem, status, pos: "top-center", timeout: 6000 });
    } else {
        $("estado-conexao").textContent = mensagem;
    }
}

async function atualizarEstado() {
    const pendentes = (await todos("provas")).filter((p) => p.pendente).length;
    const conexao = navigator.onLine ? "Com internet." : "Sem internet: as respostas ficam guardadas neste aparelho.";
    const envio = pendentes === 0
        ? "Nenhuma resposta esperando envio."
        : `${pendentes} ${pendentes === 1 ? "aluno com respostas" : "alunos com respostas"} esperando envio.`;
    const estado = $("estado-conexao");
    estado.textContent = `${conexao} ${envio}`;
    estado.classList.toggle("sem-conexao", !navigator.onLine);
    $("sincronizar").disabled = pendentes === 0 || !navigator.onLine;
}

// ---------- Navegação entre as seções ----------

const secoes = ["inicio", "alunos", "prova", "resumo"];
function mostrar(secao, foco) {
    for (const nome of secoes) $(`secao-${nome}`).hidden = nome !== secao;
    window.scrollTo(0, 0);
    if (foco) $(foco)?.focus();
}

let pacoteAtual;
let provaAtual;
let questoesAtuais = [];
let indiceAtual = 0;

// ---------- Turmas baixadas ----------

async function listarTurmas() {
    const pacotes = await todos("pacotes");
    const provas = await todos("provas");
    const lista = $("lista-turmas");
    lista.replaceChildren();
    $("sem-turmas").hidden = pacotes.length > 0;

    for (const pacote of pacotes.sort((a, b) => a.turma.nome.localeCompare(b.turma.nome, "pt-BR"))) {
        const daTurma = provas.filter((p) => p.pacote === pacote.chave);
        const pendentes = daTurma.filter((p) => p.pendente).length;

        const item = document.createElement("li");
        item.className = "uk-flex uk-flex-between uk-flex-middle uk-flex-wrap";
        const texto = document.createElement("div");
        const titulo = document.createElement("strong");
        titulo.textContent = `${pacote.turma.escola} › ${pacote.turma.etapa} › ${pacote.turma.nome}`;
        const detalhe = document.createElement("div");
        detalhe.className = "uk-text-meta";
        detalhe.textContent = `${pacote.avaliacao.codigo} · baixada em ${new Date(pacote.baixadoEm).toLocaleString("pt-BR")}`
            + (pendentes ? ` · ${pendentes} esperando envio` : "");
        texto.append(titulo, detalhe);

        const acoes = document.createElement("div");
        const aplicar = botao("Aplicar", "uk-button uk-button-primary uk-button-small", () => abrirTurma(pacote.chave));
        const remover = botao("Remover", "uk-button uk-button-default uk-button-small uk-margin-small-left", () => removerTurma(pacote, pendentes));
        acoes.append(aplicar, remover);

        item.append(texto, acoes);
        lista.append(item);
    }
}

function botao(texto, classe, acao) {
    const elemento = document.createElement("button");
    elemento.type = "button";
    elemento.className = classe;
    elemento.textContent = texto;
    elemento.addEventListener("click", acao);
    return elemento;
}

async function removerTurma(pacote, pendentes) {
    const pergunta = pendentes
        ? `Há ${pendentes} aluno(s) com respostas que ainda não foram enviadas. Removendo a turma, essas respostas se perdem. Remover mesmo assim?`
        : "Remover a turma deste aparelho? Os dados dos alunos saem do navegador.";
    if (!window.confirm(pergunta)) return;

    for (const prova of await todos("provas")) {
        if (prova.pacote === pacote.chave) await apagar("provas", prova.chave);
    }
    await apagar("pacotes", pacote.chave);
    await listarTurmas();
    await atualizarEstado();
}

// Baixa (ou atualiza) a turma. Respostas já guardadas aqui valem mais que as do servidor.
async function baixarTurma(evento) {
    evento.preventDefault();
    const turmaId = $("TurmaId").value;
    if (!turmaId) return;

    const enviar = evento.target.querySelector("button[type=submit]");
    enviar.disabled = true;
    try {
        const resposta = await fetch(`/aplicador/offline/pacote?turmaId=${encodeURIComponent(turmaId)}`, {
            headers: { Accept: "application/json" },
            credentials: "same-origin",
        });
        if (resposta.redirected || !(resposta.headers.get("content-type") ?? "").includes("json")) {
            avisar("Sua sessão expirou. Entre de novo e volte a esta página.", "danger");
            return;
        }
        const dados = await resposta.json();
        if (!resposta.ok) {
            avisar(dados.erro ?? "Não foi possível baixar a turma.", "danger");
            return;
        }

        const chave = `${dados.avaliacao.id}-${dados.turma.id}`;
        await gravar("pacotes", { chave, ...dados });
        for (const aluno of dados.alunos) {
            const chaveProva = `${dados.avaliacao.id}-${aluno.id}`;
            const existente = await obter("provas", chaveProva);
            if (!existente && Object.keys(aluno.respostas).length > 0) {
                await gravar("provas", {
                    chave: chaveProva, pacote: chave, avaliacaoId: dados.avaliacao.id, alunoId: aluno.id,
                    respostas: aluno.respostas, concluida: false, enviada: false, pendente: false, erro: null,
                });
            }
        }

        avisar(`Turma ${dados.turma.nome} baixada: ${dados.alunos.length} alunos e ${dados.questoes.length} questões.`, "success");
        await pedirArmazenamentoPersistente();
        await listarTurmas();
    } catch {
        avisar("Sem conexão com o servidor. Baixe a turma quando a internet voltar.", "danger");
    } finally {
        enviar.disabled = false;
    }
}

// ---------- Alunos da turma ----------

function situacao(aluno, prova, total) {
    if (aluno.concluida || prova?.enviada) return { texto: "Concluída", fechada: true };
    if (prova?.concluida) return { texto: "Concluída · esperando envio", fechada: true };
    const respondidas = prova ? Object.keys(prova.respostas).length : 0;
    if (respondidas > 0) return { texto: `Em andamento: ${respondidas} de ${total}`, fechada: false };
    return { texto: "Não iniciada", fechada: false };
}

async function abrirTurma(chave) {
    pacoteAtual = await obter("pacotes", chave);
    if (!pacoteAtual) return;
    $("titulo-alunos").textContent = `${pacoteAtual.turma.nome} · ${pacoteAtual.avaliacao.codigo}`;

    const lista = $("lista-alunos");
    lista.replaceChildren();
    for (const aluno of pacoteAtual.alunos) {
        const prova = await obter("provas", `${pacoteAtual.avaliacao.id}-${aluno.id}`);
        const estado = situacao(aluno, prova, pacoteAtual.questoes.length);

        const item = document.createElement("li");
        item.className = "uk-flex uk-flex-between uk-flex-middle";
        const texto = document.createElement("div");
        const nome = document.createElement("span");
        nome.textContent = aluno.nome;
        const detalhe = document.createElement("div");
        detalhe.className = "uk-text-meta";
        detalhe.textContent = estado.texto + (prova?.erro ? ` · ${prova.erro}` : "");
        texto.append(nome, detalhe);
        item.append(texto);
        if (!estado.fechada) {
            item.append(botao(Object.keys(prova?.respostas ?? {}).length ? "Continuar" : "Começar",
                "uk-button uk-button-primary uk-button-small", () => comecarProva(aluno)));
        }
        lista.append(item);
    }
    mostrar("alunos", "titulo-alunos");
}

// ---------- Prova ----------

async function comecarProva(aluno) {
    const chave = `${pacoteAtual.avaliacao.id}-${aluno.id}`;
    provaAtual = await obter("provas", chave) ?? {
        chave, pacote: pacoteAtual.chave, avaliacaoId: pacoteAtual.avaliacao.id, alunoId: aluno.id,
        respostas: {}, concluida: false, enviada: false, pendente: false, erro: null,
    };
    provaAtual.nome = aluno.nome;

    // Por disciplina e, dentro dela, na ordem do servidor (a mesma da aplicação online).
    questoesAtuais = [...pacoteAtual.questoes].sort((a, b) =>
        a.disciplina.localeCompare(b.disciplina, "pt-BR") || pacoteAtual.questoes.indexOf(a) - pacoteAtual.questoes.indexOf(b));
    const primeiraSemResposta = questoesAtuais.findIndex((q) => !provaAtual.respostas[q.id]);
    if (primeiraSemResposta === -1) {
        mostrarResumo();
    } else {
        indiceAtual = primeiraSemResposta;
        mostrarQuestao();
    }
}

function lerDelta(conteudo) {
    if (!conteudo) return [];
    try {
        return JSON.parse(conteudo);
    } catch {
        return [{ insert: `${conteudo}\n` }];
    }
}

// Texto rico (Delta do Quill) só para leitura, como na tela online.
function textoRico(conteudo) {
    const elemento = document.createElement("div");
    const quill = new Quill(elemento, { theme: "snow", modules: { toolbar: false }, readOnly: true });
    quill.setContents(lerDelta(conteudo), "silent");
    quill.root.removeAttribute("contenteditable");
    quill.root.removeAttribute("role");
    quill.root.tabIndex = -1;
    return elemento;
}

function mostrarQuestao() {
    const questao = questoesAtuais[indiceAtual];
    const daDisciplina = questoesAtuais.filter((q) => q.disciplinaId === questao.disciplinaId);
    const posicao = daDisciplina.indexOf(questao) + 1;
    const ultima = indiceAtual === questoesAtuais.length - 1;

    $("aluno-da-prova").textContent = provaAtual.nome;
    $("titulo-questao").textContent = `${questao.disciplina} · Item ${questao.item}`;
    $("posicao-questao").textContent = `Questão ${posicao} de ${daDisciplina.length} · ${indiceAtual + 1} de ${questoesAtuais.length} na prova`;
    $("enunciado-offline").replaceChildren(textoRico(questao.enunciado));

    const alternativas = $("alternativas-offline");
    alternativas.replaceChildren();
    questao.alternativas.forEach((alternativa, i) => {
        const item = document.createElement("li");
        const rotulo = document.createElement("label");
        rotulo.className = "alternativa-prova";
        const radio = document.createElement("input");
        radio.type = "radio";
        radio.className = "uk-radio";
        radio.name = "alternativa";
        radio.value = alternativa.id;
        radio.id = `alternativa-offline-${i}`;
        radio.checked = provaAtual.respostas[questao.id] === alternativa.id;
        radio.addEventListener("change", () => { $("confirmar").disabled = false; });
        const letra = document.createElement("span");
        letra.className = "letra";
        letra.textContent = `${String.fromCharCode(65 + i)})`;
        const texto = textoRico(alternativa.descricao);
        texto.classList.add("uk-flex-1");
        rotulo.append(radio, letra, texto);
        item.append(rotulo);
        alternativas.append(item);
    });

    $("confirmar").textContent = ultima ? "Confirmar e revisar" : "Confirmar e avançar";
    $("confirmar").disabled = !provaAtual.respostas[questao.id];
    $("anterior").textContent = indiceAtual === 0 ? "Voltar aos alunos" : "Anterior";
    mostrar("prova", "titulo-questao");
}

async function confirmarResposta() {
    const marcada = document.querySelector("#alternativas-offline input:checked");
    if (!marcada) return;
    const questao = questoesAtuais[indiceAtual];
    provaAtual.respostas[questao.id] = Number(marcada.value);
    provaAtual.pendente = true;
    provaAtual.erro = null;
    await salvarProva();

    if (indiceAtual < questoesAtuais.length - 1) {
        indiceAtual++;
        mostrarQuestao();
    } else {
        mostrarResumo();
    }
}

async function salvarProva() {
    const { nome, ...prova } = provaAtual;
    await gravar("provas", prova);
    await atualizarEstado();
}

function mostrarResumo() {
    const respondidas = questoesAtuais.filter((q) => provaAtual.respostas[q.id]).length;
    $("titulo-resumo").textContent = `Revisão · ${provaAtual.nome}`;
    $("resumo-contagem").textContent = `${respondidas} de ${questoesAtuais.length} questões respondidas.`;

    const lista = $("resumo-questoes");
    lista.replaceChildren();
    questoesAtuais.forEach((questao, i) => {
        const escolhida = questao.alternativas.findIndex((a) => a.id === provaAtual.respostas[questao.id]);
        const item = document.createElement("li");
        item.className = "uk-flex uk-flex-between uk-flex-middle";
        const texto = document.createElement("span");
        texto.textContent = `${questao.disciplina} · Item ${questao.item}: ${escolhida >= 0 ? String.fromCharCode(65 + escolhida) : "sem resposta"}`;
        item.append(texto, botao("Ver", "uk-button uk-button-text", () => { indiceAtual = i; mostrarQuestao(); }));
        lista.append(item);
    });
    $("concluir").disabled = respondidas === 0;
    mostrar("resumo", "titulo-resumo");
}

async function concluirProva() {
    const respondidas = Object.keys(provaAtual.respostas).length;
    const faltam = questoesAtuais.length - respondidas;
    const pergunta = faltam > 0
        ? `Faltam ${faltam} questões sem resposta. Depois de concluir não dá para mudar. Concluir a prova?`
        : "Depois de concluir não dá para mudar as respostas. Concluir a prova?";
    if (!window.confirm(pergunta)) return;

    provaAtual.concluida = true;
    provaAtual.pendente = true;
    await salvarProva();
    avisar(`Prova de ${provaAtual.nome} concluída neste aparelho.`, "success");
    await abrirTurma(pacoteAtual.chave);
    if (navigator.onLine) sincronizar();
}

// ---------- Sincronização ----------

let sincronizando = false;
async function sincronizar() {
    if (sincronizando || !navigator.onLine) return;
    const pendentes = (await todos("provas")).filter((p) => p.pendente);
    if (pendentes.length === 0) return;

    sincronizando = true;
    let enviadas = 0;
    try {
        const token = await novoToken();
        if (!token) return;

        for (const prova of pendentes) {
            const resposta = await fetch("/aplicador/offline/sincronizar", {
                method: "POST",
                credentials: "same-origin",
                headers: { "Content-Type": "application/json", Accept: "application/json", RequestVerificationToken: token },
                body: JSON.stringify({
                    avaliacaoId: prova.avaliacaoId,
                    alunoId: prova.alunoId,
                    respostas: Object.entries(prova.respostas).map(([questaoId, alternativaId]) => ({ questaoId: Number(questaoId), alternativaId })),
                    concluir: prova.concluida,
                }),
            });

            if (resposta.redirected || resposta.status === 401) {
                avisarSessaoExpirada();
                return;
            }
            if (resposta.status >= 500) {
                avisar("O servidor não respondeu. As respostas continuam guardadas; tente de novo mais tarde.", "warning");
                return;
            }

            const dados = await resposta.json().catch(() => ({}));
            if (resposta.ok) {
                prova.pendente = false;
                prova.erro = null;
                if (dados.situacao === "concluida" || dados.situacao === "jaConcluida") {
                    prova.concluida = true;
                    prova.enviada = true;
                } else if (dados.situacao === "semRespostas") {
                    prova.concluida = false;
                    prova.erro = "nenhuma resposta para concluir";
                }
                enviadas++;
            } else {
                // Dado que o servidor recusa (turma mudou, aluno removido): não adianta reenviar.
                prova.pendente = false;
                prova.erro = dados.erro ?? `recusado pelo servidor (${resposta.status})`;
            }
            await gravar("provas", prova);
        }
        if (enviadas > 0) avisar(`Respostas de ${enviadas} ${enviadas === 1 ? "aluno enviadas" : "alunos enviadas"}.`, "success");
    } catch {
        avisar("A conexão caiu durante o envio. O que faltou fica guardado para a próxima tentativa.", "warning");
    } finally {
        sincronizando = false;
        await atualizarEstado();
        await listarTurmas();
        if (!$("secao-alunos").hidden && pacoteAtual) await abrirTurma(pacoteAtual.chave);
    }
}

async function novoToken() {
    const resposta = await fetch("/aplicador/offline/token", { headers: { Accept: "application/json" }, credentials: "same-origin" });
    if (resposta.redirected || !resposta.ok || !(resposta.headers.get("content-type") ?? "").includes("json")) {
        avisarSessaoExpirada();
        return null;
    }
    return (await resposta.json()).token;
}

function avisarSessaoExpirada() {
    avisar("Sua sessão expirou. Entre de novo (as respostas continuam guardadas) e volte a esta página para enviar.", "warning");
    const estado = $("estado-conexao");
    const link = document.createElement("a");
    link.href = `/?ReturnUrl=${encodeURIComponent("/aplicador/offline/")}`;
    link.textContent = " Entrar de novo";
    estado.append(link);
}

// ---------- Service worker ----------

async function registrarServiceWorker() {
    if (!("serviceWorker" in navigator)) return;
    try {
        await navigator.serviceWorker.register(raiz.dataset.sw, { scope: "/aplicador/offline/" });
        const pronto = await navigator.serviceWorker.ready;
        const urls = [location.pathname, ...performance.getEntriesByType("resource").map((r) => r.name)];
        pronto.active?.postMessage({ tipo: "guardar", urls });
    } catch {
        avisar("Este navegador não permitiu guardar a página para uso sem internet.", "warning");
    }
}

async function pedirArmazenamentoPersistente() {
    // Pede ao navegador para não apagar os dados guardados quando faltar espaço.
    try {
        await navigator.storage?.persist?.();
    } catch {
        // Sem suporte: segue com o armazenamento comum.
    }
}

// ---------- Início ----------

if (raiz) {
    $("form-baixar")?.addEventListener("submit", baixarTurma);
    $("sincronizar").addEventListener("click", sincronizar);
    $("confirmar").addEventListener("click", confirmarResposta);
    $("anterior").addEventListener("click", () => {
        if (indiceAtual === 0) abrirTurma(pacoteAtual.chave);
        else { indiceAtual--; mostrarQuestao(); }
    });
    $("concluir").addEventListener("click", concluirProva);
    for (const voltar of document.querySelectorAll("[data-voltar]")) {
        voltar.addEventListener("click", async () => {
            if (voltar.dataset.voltar === "alunos" && pacoteAtual) await abrirTurma(pacoteAtual.chave);
            else { await listarTurmas(); mostrar("inicio"); }
        });
    }
    window.addEventListener("online", () => { atualizarEstado(); sincronizar(); });
    window.addEventListener("offline", atualizarEstado);

    (async () => {
        if (!("indexedDB" in window)) {
            $("estado-conexao").textContent = "Este navegador não guarda dados para uso sem internet.";
            return;
        }
        await listarTurmas();
        await atualizarEstado();
        registrarServiceWorker();
        sincronizar();
    })();
}
