// Empacota o front-end de Assets/ em wwwroot/dist com esbuild.
//   npm run build   gera os arquivos minificados
//   npm run watch   regera a cada alteração (desenvolvimento)
import * as esbuild from "esbuild";
import { rmSync } from "node:fs";

const watch = process.argv.includes("--watch");
const outdir = "wwwroot/dist";

rmSync(outdir, { recursive: true, force: true });

const options = {
    entryPoints: {
        app: "Assets/js/app.js",
        editor: "Assets/js/editor.js",
        offline: "Assets/js/offline.js",
        sw: "Assets/js/sw.js",
        "app-style": "Assets/css/app.css",
        "editor-style": "Assets/css/editor.css",
    },
    outdir,
    bundle: true,
    minify: !watch,
    sourcemap: watch ? "inline" : false,
    // Navegadores de 2022 em diante (Quill 2 e simple-datatables já exigem recursos dessa época).
    target: ["chrome100", "firefox100", "safari15.4"],
    format: "iife",
    // Fontes e imagens referenciadas pelo CSS vão para dist/ com hash no nome.
    loader: { ".woff": "file", ".woff2": "file", ".svg": "file", ".png": "file" },
    assetNames: "assets/[name]-[hash]",
    logLevel: "info",
    legalComments: "linked",
};

if (watch) {
    const context = await esbuild.context(options);
    await context.watch();
} else {
    await esbuild.build(options);
}
