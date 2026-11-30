# Semana 4 — Ver

Objectivo da semana: pôr à frente das pessoas o que o motor já calcula, cada uma só com o que é seu.
Dashboard multi-unidade, mapa de calor em tempo real, gráfico de cada sensor com previsão, autenticação,
perfis e acesso por unidade.

> **Mudança em relação ao documento de requisitos:** o frontend é em **Next.js** (e não em Blazor), com
> Tailwind e shadcn/ui. O tempo real usa Server-Sent Events (e não SignalR). Ver
> [ADR 0010](docs/adr/0010-frontend-nextjs-bff-e-sse.md).

---

## O que já está feito

| Requisito | Onde está |
| --- | --- |
| RF-28 Visão geral multi-unidade | `GET /api/painel` (`Application/Painel/PainelService.cs`); página `web/src/app/(painel)/page.tsx` |
| RF-29 Mapa de calor em tempo real | `GET /api/silos/{id}/mapa`; `web/src/components/mapa-calor.tsx` |
| RF-30 Gráfico com limites e previsão | `GET /api/sensores/{id}/grafico`; `web/src/components/grafico-sensor.tsx` |
| RF-34 Autenticação e perfis | ASP.NET Core Identity + JWT (`Infrastructure/Identidade/`, `Api/Autenticacao/Seguranca.cs`) |
| RF-35 Dados por cliente e unidade | `Application/Acesso/ControloAcesso.cs` + filtro `.ComAcesso(...)` em cada rota |
| RNF-04 Identity, hash, bloqueio | PBKDF2, palavras-passe fortes, 5 tentativas → 15 min de bloqueio |
| RNF-05 Autorização em todas as rotas | Cada grupo de endpoints exige perfil; cada Id na rota é verificado contra as unidades do utilizador |
| RNF-09 Gráficos com agregados horários | Médias, mínimos e máximos por hora no `PainelService.GraficoAsync` |
| RNF-11 Alerta no ecrã em < 1 min | `GET /api/eventos` (SSE) → `web/src/components/eventos-provider.tsx` (na prática, ~1 s) |
| RNF-12 Responsivo; estado com cor + texto + ícone | `web/src/components/estado.tsx`; menu lateral no telemóvel |
| RNF-13 Vírgula decimal e hora de Luanda | `web/src/lib/formato.ts` |
| HU-01 Ver o risco de um relance | Painel: estado, índice de risco, dias até ao crítico, alertas, gateways |
| HU-03 Ver onde está o problema | Mapa: cabos em colunas, níveis em linhas; avariado às riscas com "sem dados válidos"; tocar abre o gráfico |
| HU-06 Confirmar o que fiz | Página do alerta: reconhecer, tratar, resolver com acção; o nome vem do login |
| HU-12 Ver só o que é meu | O operador de Benguela recebe **403** num silo do Lobito, mesmo escrevendo o endereço à mão |

**Testes:** 153 no total (110 do domínio, 9 do gateway e 34 de integração da API). Os novos provam 401
sem token, 403 por perfil e por unidade, listas filtradas, gestão de utilizadores, mapa, gráfico com
previsão e o evento em tempo real a chegar ao ecrã de outro utilizador.

---

## Perfis

| Perfil | Vê | Pode |
| --- | --- | --- |
| Administrador | todas as unidades | tudo, incluindo utilizadores e clientes |
| Técnico (TECNIMIL) | todas as unidades | gateways, conectores, silos novos, parâmetros, alertas, demonstração |
| Gestor | as suas unidades | parâmetros por silo, reanalisar, tratar alertas |
| Operador | as suas unidades | tratar alertas (reconhecer, tratamento, resolver) |
| Director | as suas unidades | só ler |

Utilizadores de demonstração (palavra-passe `SiloWatch!2026`, ou a do `.env`):

| Email | Perfil | Unidades |
| --- | --- | --- |
| `admin@silowatch.local` | Administrador | todas |
| `tecnico@tecnimil-exemplo.ao` | Técnico | todas |
| `gestor@moagem-exemplo.ao` | Gestor | Benguela e Lobito |
| `director@moagem-exemplo.ao` | Director | Benguela e Lobito |
| `operador@moagem-exemplo.ao` | Operador | **só Benguela** |

---

## Como funciona o login (BFF)

```
 Browser ──► Next.js /api/sessao/login ──► API POST /api/auth/login  (Identity verifica a palavra-passe)
            ◄── cookie httpOnly "sw_sessao" (o JWT)  ◄── { token, utilizador }

 Browser ──► Next.js /api/sw/painel  (leva o cookie) ──► API GET /api/painel  (Authorization: Bearer <token>)
```

O browser nunca vê o token. A API verifica o token, o perfil e a unidade em cada pedido.

---

## Lê o código por esta ordem

1. `Api/Autenticacao/Seguranca.cs` — políticas por perfil, criação do token, `UtilizadorActualHttp` e o
   filtro `ComAcesso`.
2. `Application/Acesso/ControloAcesso.cs` — como se descobre a unidade de um silo, sensor, alerta...
3. `Infrastructure/Identidade/GestaoUtilizadores.cs` — login, bloqueio, criar e editar utilizadores.
4. `Api/Endpoints/*.cs` — repara no `.RequireAuthorization(...)` e no `.ComAcesso(...)` de cada rota.
5. `Application/Painel/PainelService.cs` — painel, mapa e gráfico (com a previsão).
6. `Api/Endpoints/PainelEndpoints.cs` — o endpoint SSE `/api/eventos`.
7. `web/src/app/api/` — o BFF (login, logout e o encaminhamento).
8. `web/src/components/eventos-provider.tsx` — o tempo real no browser.
9. `web/src/components/mapa-calor.tsx` e `grafico-sensor.tsx` — o que o gestor vê.
10. `tests/SiloWatch.Api.Tests/SegurancaTests.cs` e `PainelTests.cs`.

---

## Passos para testar

### Opção A — tudo em contentores

```bash
cp .env.example .env      # na primeira vez (ou acrescenta ao teu .env as linhas novas do .env.example)
docker compose up --build
```

- Dashboard: <http://localhost:3000>
- Emails dos alertas: <http://localhost:8025>
- API (Scalar): <http://localhost:8080/scalar>

### Opção B — desenvolvimento

```bash
docker compose up -d sqlserver mailpit
dotnet run --project src/SiloWatch.Api            # noutro terminal
dotnet run --project src/SiloWatch.Gateway        # noutro terminal (opcional: leituras ao vivo)
cd web && cp .env.example .env.local && npm install && npm run dev   # http://localhost:3000
```

### O guião

1. Entra como **gestor@moagem-exemplo.ao**. O painel mostra as duas unidades, os 6 silos em Normal e o
   estado do gateway.
2. Sai e entra como **tecnico@tecnimil-exemplo.ao**. Abre o **Silo S3**: o mapa de calor tem 6 cabos × 8 níveis.
3. Noutra janela (ou noutro browser), entra como **operador@moagem-exemplo.ao** e deixa o painel aberto.
4. Como técnico, no cartão **Demonstração** do S3, carrega em **Ponto quente (6 dias)**.
   - O S3.C2.N4 fica âmbar no mapa, com o ícone de atenção.
   - Na janela do operador, **sem recarregar**, aparece um aviso e o S3 passa a Atenção (tempo real).
   - Em <http://localhost:8025> chegam os emails para o gestor e para o operador.
5. Toca no sensor S3.C2.N4: o gráfico mostra a subida, as linhas de 28 °C e 32 °C e a previsão a tracejado
   até ao crítico, com a data prevista.
6. Carrega em **Ponto quente piora (8 dias)**: o alerta passa a Crítico (aviso vermelho para o operador).
7. Como operador: **Alertas** → abre o alerta → **Reconhecer** → **Resolver…** com "Arejamento" e uma
   descrição. O histórico mostra "Reconhecido por Operador de Benguela" e a hora.
8. **Acesso por unidade (HU-12):** como operador, o painel só mostra Benguela. Se colares na barra de
   endereço o link de um silo do Lobito (copia-o da sessão do gestor), aparece "Sem acesso".
9. **Perfis:** como Director, os botões de tratar alertas não aparecem (e a API responde 403 se tentar).
10. Como **admin@silowatch.local**: **Utilizadores** → cria um Operador só do Lobito, entra com ele e
    confirma que só vê o Lobito. Desactiva-o e confirma que já não entra.
11. Como técnico, **Repor silo saudável** no S3.

### Experimentar a API no Scalar

Desde esta semana a API exige login. Em `/scalar`: `POST /api/auth/login` com
`{ "email": "admin@silowatch.local", "palavraPasse": "SiloWatch!2026" }` → copia o `token` →
botão **Authentication** → Bearer → cola o token. Os exemplos do `SiloWatch.Api.http` também precisam do
cabeçalho `Authorization: Bearer <token>`.

---

## Se algo correr mal

| Sintoma | Causa provável |
| --- | --- |
| `docker compose` diz "Falta SILOWATCH_JWT_CHAVE no .env" | Versão antiga do `docker-compose.yml`. Desde a semana 6, o `.env` é opcional e há valores de demonstração. |
| A API não arranca: "Falta Jwt:Chave" | Em produção, define `Jwt__Chave` (32+ caracteres). Em desenvolvimento já vem no `appsettings.Development.json`. |
| Login: "A API do SiloWatch não responde" | A API não está a correr ou `SILOWATCH_API_URL` (em `web/.env.local`) está errado. |
| Login: "Email ou palavra-passe errados" com os utilizadores de demonstração | Falta `Demo:PalavraPasse` (ou `SILOWATCH_DEMO_PALAVRA_PASSE`), por isso não foram criados; vê o log da API. |
| "Conta bloqueada temporariamente" | 5 tentativas erradas. Espera 15 min ou o administrador define uma palavra-passe nova. |
| O indicador "Tempo real" fica vermelho | A ligação SSE caiu (API reiniciada?). Volta a ligar sozinha; entretanto o SWR actualiza de minuto a minuto. |
| Scalar responde 401 em tudo | Falta colar o token (ver acima). |

---

## O que ficou de fora

- **RF-36 auditoria** (Should) e **RN-11 escalonamento** (Should).
- **Renovar o token** sem voltar a fazer login: a sessão dura 8 h.
- **Reprodução do histórico** (RF-31, Could).

## Próxima semana: decidir

Meteorologia real de cada unidade e recomendação de arejamento (RF-23, RF-24), lotes e stock (RF-12, RF-13),
risco em toneladas e kwanzas e ordem de escoamento (RF-26, RF-27).
