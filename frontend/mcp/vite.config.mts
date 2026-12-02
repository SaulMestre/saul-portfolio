import { defineConfig } from "vite";
import { viteSingleFile } from "vite-plugin-singlefile";
import { fileURLToPath } from "node:url";

export default defineConfig({
  plugins: [viteSingleFile()],
  css: { postcss: fileURLToPath(new URL("../", import.meta.url)) },
  build: {
    outDir: "../../backend/src/Portfolio.Api/McpAssets",
    emptyOutDir: true,
  },
});
