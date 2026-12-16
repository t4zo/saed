// Service worker da aplicação sem internet. Escopo: /aplicador/offline/ (o servidor manda
// Service-Worker-Allowed para este arquivo). Guarda a página e os arquivos que ela usa; os dados
// (turmas e respostas) ficam no IndexedDB, por conta de offline.js.
//
// - Página: rede primeiro, cópia guardada quando não há conexão.
// - CSS, JS, fontes e imagens do app: cópia guardada primeiro (as URLs têm hash do conteúdo).
// - Pacote, token e sincronização: sempre pela rede.
const CACHE = "saed-offline-v1";
const PAGINA = "/aplicador/offline/";
const ESTATICOS = ["/dist/", "/lib/", "/assets/", "/favicon.png"];

self.addEventListener("install", () => self.skipWaiting());

self.addEventListener("activate", (evento) => {
    evento.waitUntil((async () => {
        for (const nome of await caches.keys()) {
            if (nome !== CACHE) await caches.delete(nome);
        }
        await self.clients.claim();
    })());
});

// Na primeira visita a página ainda não passa pelo service worker: ela manda a lista do que carregou.
self.addEventListener("message", (evento) => {
    if (evento.data?.tipo === "guardar" && Array.isArray(evento.data.urls)) {
        evento.waitUntil(guardar(evento.data.urls));
    }
});

async function guardar(urls) {
    const cache = await caches.open(CACHE);
    for (const url of new Set(urls)) {
        const endereco = new URL(url, self.location.origin);
        if (endereco.origin !== self.location.origin) continue;
        if (endereco.pathname !== PAGINA && !ESTATICOS.some((p) => endereco.pathname.startsWith(p))) continue;
        try {
            const resposta = await fetch(endereco, { credentials: "same-origin" });
            if (resposta.ok && !resposta.redirected) {
                await cache.put(endereco.pathname === PAGINA ? PAGINA : endereco.href, resposta);
            }
        } catch {
            // Sem rede agora: fica para a próxima visita.
        }
    }
}

self.addEventListener("fetch", (evento) => {
    const pedido = evento.request;
    if (pedido.method !== "GET") return;

    const url = new URL(pedido.url);
    if (url.origin !== self.location.origin) return;

    if (pedido.mode === "navigate") {
        evento.respondWith(pagina(pedido));
    } else if (ESTATICOS.some((p) => url.pathname.startsWith(p))) {
        evento.respondWith(estatico(pedido));
    }
});

async function pagina(pedido) {
    const cache = await caches.open(CACHE);
    try {
        const resposta = await fetch(pedido);
        // Sessão vencida redireciona para o login: essa resposta não substitui a cópia boa.
        if (resposta.ok && !resposta.redirected && new URL(resposta.url).pathname === PAGINA) {
            await cache.put(PAGINA, resposta.clone());
        }
        return resposta;
    } catch {
        const guardada = await cache.match(PAGINA);
        return guardada ?? new Response("Sem conexão, e esta página ainda não foi guardada neste aparelho.", {
            status: 503,
            headers: { "Content-Type": "text/plain; charset=utf-8" },
        });
    }
}

async function estatico(pedido) {
    const cache = await caches.open(CACHE);
    const guardado = await cache.match(pedido);
    if (guardado) return guardado;
    try {
        const resposta = await fetch(pedido);
        if (resposta.ok) await cache.put(pedido, resposta.clone());
        return resposta;
    } catch {
        return Response.error();
    }
}
