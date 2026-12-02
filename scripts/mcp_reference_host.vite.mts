// Build the pinned upstream host source with the portfolio's audited toolchain.
import { defineConfig } from "vite";
import { viteSingleFile } from "vite-plugin-singlefile";

const input = process.env.INPUT;
if (input !== "index.html" && input !== "sandbox.html") {
  throw new Error("Expected an official basic-host HTML entry");
}

export default defineConfig({
  plugins: [viteSingleFile()],
  oxc: { jsx: { runtime: "automatic" } },
  build: {
    rollupOptions: { input },
    outDir: input === "index.html" ? "dist-host" : "dist-sandbox",
    emptyOutDir: true,
  },
});
