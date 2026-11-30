# Semana 6 — Apresentar (em curso)

Objectivo da semana: os "Should" que couberem, testes finais, README final, guião da demonstração e vídeo.

| Tarefa | Estado |
| --- | --- |
| RN-11 / RF-22 Escalonamento de alertas críticos | ✅ feito |
| RF-32 Relatório PDF semanal por silo (Should) | por fazer |
| RF-36 Registo de auditoria (Should) | por fazer |
| README final (arranque com um comando em Windows, Linux e macOS; guião da demonstração; problemas comuns) | ✅ feito |
| Vídeo de 3 min | por fazer |

---

## Escalonamento de alertas (RN-11, RF-22)

**O que é:** se um alerta grave não for tratado a tempo, o SiloWatch avisa quem tem mais responsabilidade.
Um alerta **Crítico** que ninguém **reconheceu** em **2 h** é enviado ao **Gestor**; em **6 h**, ao
**Director**. Assim, um problema grave nunca fica esquecido só porque uma pessoa não viu o aviso.

| Hora | O que acontece |
| --- | --- |
| 02:00 | O S3 passa a Crítico. O alerta vai para o gestor e o operador (email, SMS, WhatsApp). |
| 04:00 | Ninguém carregou em "Reconhecer" → **email "ESCALONAMENTO" ao Gestor**. |
| 08:00 | Continua por reconhecer → **email "ESCALONAMENTO" ao Director**. |

Regras:

- O relógio conta **desde que o alerta passou a Crítico** (um alerta pode nascer em Atenção e piorar depois).
- Só alertas **operacionais** (os de sensor avariado vão para o técnico e não escalam).
- **Reconhecer** (ou começar a tratar) pára o escalonamento.
- Sobe **um degrau de cada vez** e nunca repete: cada degrau é avisado uma só vez.
- Cada envio fica registado nas notificações do alerta; o histórico mostra "Escalado ao Gestor/Director".

### Onde está o código

| Parte | Ficheiro |
| --- | --- |
| A regra ("já é altura de escalar?") | `Domain/Entidades/Alerta.cs`: `CriticoDesde`, `EscalonamentoDevido`, `Escalar` |
| A tarefa de minuto a minuto ("a parte do tempo") | `Api/Analise/EscalonamentoWorker.cs` |
| Procurar, avisar, marcar e gravar | `Application/Alertas/EscalonamentoService.cs` |
| O email/SMS de escalonamento | `NotificacaoService.EscalarAsync` |
| Ecrã | `web/.../alertas/[id]/detalhe-alerta.tsx` (aviso "Alerta crítico por reconhecer", histórico) |
| Testes | `tests/SiloWatch.Domain.Tests/EscalonamentoTests.cs` (6), `tests/SiloWatch.Api.Tests/EscalonamentoApiTests.cs` |

O teste de integração não espera 2 horas: dá ao serviço um **relógio adiantado** (`RelogioAdiantado`). É a
mesma ideia do `RelogioFixo` da semana 1, e é para isso que o projecto usa sempre `TimeProvider` em vez de
`DateTime.Now`.

### Configuração

| Chave | Omissão | Para que serve |
| --- | --- | --- |
| `Escalonamento:Activo` | `true` | Liga ou desliga o escalonamento |
| `Escalonamento:MinutosGestor` | `120` | Minutos sem reconhecimento até avisar o Gestor |
| `Escalonamento:MinutosDirector` | `360` | Minutos sem reconhecimento até avisar o Director |
| `Escalonamento:IntervaloSegundos` | `60` | De quanto em quanto tempo se verifica |

### Ver a funcionar em minutos (demonstração)

```bash
# Com dotnet run (PowerShell: $env:Escalonamento__MinutosGestor="1"; ...)
Escalonamento__MinutosGestor=1 Escalonamento__MinutosDirector=2 Escalonamento__IntervaloSegundos=15 \
  dotnet run --project src/SiloWatch.Api
```

Em Docker, descomente as três linhas `Escalonamento__...` do serviço `api` no `docker-compose.yml`.

1. Como técnico, no Silo S3: **Ponto quente piora (8 dias)** → alerta Crítico.
2. Não reconheças. Ao fim de 1 minuto chega ao Mailpit (<http://localhost:8025>) o email
   "ESCALONAMENTO — CRÍTICO sem reconhecimento há 1 min" para o **gestor**; ao fim de 2 minutos, para o **director**.
3. No ecrã do alerta aparece "Escalado ao Director" e o passo no histórico.
4. Repete com outro alerta e carrega em **Reconhecer** antes do primeiro minuto: não há escalonamento.

**Testes:** 193 no total (144 do domínio, 9 do gateway e 40 de integração).

---

## README final

- **Um só comando, igual nos três sistemas:** `docker compose up --build`. O `.env` passou a ser opcional: sem
  ele, o `docker-compose.yml` usa valores de demonstração (num servidor, o README explica como criar o `.env`).
- **Mac com chip Apple:** o SQL Server (só existe para Intel/AMD) está marcado com `platform: linux/amd64` e
  corre em emulação sem configurar nada.
- **Guião da demonstração** de ~10 minutos, com todas as funcionalidades, e **problemas comuns** por sistema.
- Verificado de ponta a ponta num ambiente acabado de criar, sem `.env`: 6 migrações, utilizadores, histórico,
  ponto quente → alerta → email → Crítico, escoamento, arejamento, acesso por unidade, lotes e resiliência.
