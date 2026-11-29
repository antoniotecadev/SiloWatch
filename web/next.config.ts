import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Imagem Docker pequena: o build gera .next/standalone com só o que é preciso para correr.
  output: "standalone",

  // Cache Components e Partial Prefetching desligados de propósito: todas as páginas do SiloWatch são
  // autenticadas (lêem o cookie da sessão) e os dados vêm do browser com actualização em tempo real (SSE).
  // Não há nada a pré-renderizar, e o modelo clássico (dinâmico por omissão) é mais simples de manter.
  cacheComponents: false,
  partialPrefetching: false,

  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
