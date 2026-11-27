import { fileURLToPath } from "node:url";
import { defineConfig } from "vite";
import tailwindcss from "@tailwindcss/vite";

const src = (file) => fileURLToPath(new URL(`./src/${file}`, import.meta.url));

export default defineConfig({
  plugins: [tailwindcss()],
  // No index.html: Razor renders the pages, Vite only bundles the entry points.
  input: {
    site: src("site.js"),
    admin: src("admin.js"),
    editor: src("editor.js"), // TipTap: loaded only on the editor pages
  },
  build: {
    outDir: fileURLToPath(new URL("../wwwroot/dist", import.meta.url)),
    emptyOutDir: true,
    // Fixed names: MapStaticAssets fingerprints them at dotnet build time.
    rolldownOptions: {
      output: {
        entryFileNames: "[name].js",
        chunkFileNames: "chunks/[name]-[hash].js",
        assetFileNames: "[name][extname]",
      },
    },
  },
});
