# SiloWatch — frontend (Next.js)

Dashboard do SiloWatch: painel multi-unidade, mapa de calor de cada silo, gráfico de cada sensor com
previsão, alertas e gestão de utilizadores. Next.js 16 (App Router), Tailwind 4, shadcn/ui (Radix),
SWR e Recharts.

## Arrancar em desenvolvimento

```bash
# Na raiz do repositório: base de dados, email e API
docker compose up -d sqlserver mailpit
dotnet run --project src/SiloWatch.Api

# Aqui, noutro terminal
cp .env.example .env.local
npm install
npm run dev            # http://localhost:3000
```

Utilizadores de demonstração (palavra-passe `SiloWatch!2026` em desenvolvimento):
`admin@silowatch.local`, `director@moagem-exemplo.ao`, `gestor@moagem-exemplo.ao`,
`operador@moagem-exemplo.ao` (só vê Benguela) e `tecnico@tecnimil-exemplo.ao`.

## Como está organizado

```
src/
├─ proxy.ts                         sem cookie de sessão → /login (no Next 16, o "middleware" chama-se "proxy")
├─ app/
│  ├─ api/sessao/login|logout       BFF: login na API e cookie httpOnly com o token
│  ├─ api/sw/[...caminho]           BFF: encaminha para a API com o token (inclui o SSE de /api/eventos)
│  ├─ login/                        página de entrada
│  └─ (painel)/                     páginas com sessão (o layout lê o utilizador no servidor)
│     ├─ page.tsx                   painel (RF-28)
│     ├─ silos/[id]/                mapa de calor + gráfico (RF-29, RF-30) + demonstração
│     ├─ alertas/ e alertas/[id]/   lista e ciclo de vida (RF-19, RF-20)
│     └─ utilizadores/              gestão (só Administrador)
├─ components/                      ui/ (shadcn), estado, mapa de calor, gráfico, tempo real...
└─ lib/                             config, sessão (servidor), cliente HTTP (browser), tipos, formatação
```

## Decisões

- **BFF com cookie httpOnly.** O browser nunca vê o token da API: fala só com o Next.js, que junta o
  token aos pedidos. A API continua a validar tudo (perfil e unidade). Ver ADR 0010.
- **Dados no browser com SWR.** A chave de cada pedido é o caminho na API (`painel`,
  `silos/{id}/mapa`...). Os eventos em tempo real fazem o SWR voltar a pedir só o que mudou.
- **Tempo real com Server-Sent Events**, porque passam pelo BFF (os WebSockets não passam por um
  route handler).
- **Cache Components desligado** (`next.config.ts`): todas as páginas são autenticadas e dinâmicas.
- **Estado = cor + texto + ícone** (RNF-12) em `components/estado.tsx`; números com vírgula e hora
  de Luanda (RNF-13) em `lib/formato.ts`.
