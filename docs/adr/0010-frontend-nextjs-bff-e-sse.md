# ADR 0010 — Frontend em Next.js com BFF (cookie httpOnly) e tempo real por SSE

- **Estado:** aceite (semana 4). Substitui a escolha de Blazor + MudBlazor do documento de requisitos.
- **Requisitos:** RF-28 a RF-30, RNF-04, RNF-11, RNF-12

## Contexto

O documento previa Blazor Web App com MudBlazor e SignalR. Quem desenvolve domina Next.js, o que torna o
frontend mais rápido de construir e mais fácil de manter. É preciso decidir como o browser se autentica
perante a API e como recebe as actualizações em tempo real.

## Decisão

- **Next.js 16 (App Router) + Tailwind + shadcn/ui** (componentes copiados para o projecto, em `web/`).
- **Backend for Frontend (BFF).** O login passa por `POST /api/sessao/login` do Next.js, que chama a API e
  guarda o JWT num cookie **httpOnly**, `SameSite=Lax` (e `Secure` em HTTPS). Todos os outros pedidos do
  browser vão para `/api/sw/<caminho>`, que junta o token e encaminha para a API.
  - O token nunca chega ao JavaScript do browser: um XSS não o consegue roubar.
  - Sem CORS: o browser só fala com o seu próprio domínio.
  - Pedidos que alteram dados com um `Origin` de outro site são recusados (além do `SameSite`).
  - As rotas dos gateways e o login da API não são encaminhadas.
- **A autorização continua na API.** O BFF e o `proxy.ts` só melhoram a experiência (redireccionar para
  o login, esconder botões); a regra é sempre verificada na API.
- **Tempo real com Server-Sent Events** (`GET /api/eventos`) em vez de SignalR: é HTTP normal, passa pelo
  route handler do BFF em stream e o `EventSource` do browser volta a ligar sozinho. Os eventos só dizem
  "o silo X mudou"; o SWR volta a pedir os dados, que passam pelas regras de acesso normais.

## Consequências

- Dois processos para instalar (API e frontend). O `docker-compose.yml` arranca os dois.
- O SSE tem de ser marcado `Cache-Control: no-transform`, senão a compressão do Next.js retém os eventos.
- Com muitos ecrãs abertos, cada um mantém uma ligação HTTP aberta. Para o volume previsto não é problema.
