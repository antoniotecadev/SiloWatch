# SiloWatch

> **Novo no projecto?** [Comece pela apresentação interactiva (12 slides)](https://antoniotecadev.github.io/SiloWatch/apresentacao-silowatch.html) — explica o problema, a solução e como o SiloWatch funciona.

**Plataforma de decisão para armazenamento de grão.** Lê os sensores de temperatura dos silos, de qualquer
marca e sem nunca escrever na rede da fábrica. Prevê pontos quentes antes do limite crítico, recomenda
quando arejar com a meteorologia real e indica que silo escoar primeiro, em toneladas e kwanzas.

<p align="center">
  <img src="web/public/SiloWatch.gif" alt="Prévia animada do sistema SiloWatch" width="900">
</p>

O SiloWatch é uma camada de decisão no **nível 3 da pirâmide ISA-95**. Não substitui sensores, PLCs nem o
WinCC: lê os dados que eles já produzem e acrescenta análise, recomendação e visão de negócio.

> **Estado:** semanas 1 a 5 concluídas e o escalonamento de alertas da semana 6. 201 testes automáticos.
> Tudo arranca com **um comando**, em Windows, Linux ou macOS.

---

## Índice

1. [Experimentar em 10 minutos](#1-experimentar-em-10-minutos) ← comece aqui
2. [Guião da demonstração](#2-guião-da-demonstração)
3. [O que o SiloWatch faz](#3-o-que-o-silowatch-faz)
4. [Desenvolver (sem Docker para a aplicação)](#4-desenvolver-sem-docker-para-a-aplicação)
5. [Configuração](#5-configuração)
6. [Arquitectura](#6-arquitectura)
7. [API](#7-api)
8. [Testes](#8-testes)
9. [Segurança](#9-segurança)
10. [Requisitos cobertos e decisões](#10-requisitos-cobertos-e-decisões)
11. [Problemas comuns](#11-problemas-comuns)

---

## 1. Experimentar em 10 minutos

Só precisa de **Docker** e de **Git**. Não precisa de instalar .NET, Node.js nem SQL Server: tudo corre em
contentores.

### 1.1 Instalar o que falta

| | Windows 10/11 | macOS (Intel ou Apple M1–M4) | Linux |
| --- | --- | --- | --- |
| **Docker** | [Docker Desktop](https://docs.docker.com/desktop/setup/install/windows-install/) (usa o WSL 2; o instalador trata disso) | [Docker Desktop](https://docs.docker.com/desktop/setup/install/mac-install/) | [Docker Engine](https://docs.docker.com/engine/install/) + plugin `docker compose` |
| **Git** | [Git for Windows](https://git-scm.com/download/win) | já vem com as *Command Line Tools* (`xcode-select --install`) | `sudo apt install git` (ou equivalente) |
| **Terminal** | PowerShell | Terminal | o do sistema |

Requisitos da máquina: **4 GB de memória livres** para o Docker (o SQL Server precisa de 2 GB) e cerca de
**6 GB de disco** para as imagens.

Antes de continuar, confirme que o Docker está a correr. Em Windows e macOS, abra o Docker Desktop e espere
pelo "Engine running". Depois, no terminal:

```bash
docker compose version
```

Deve mostrar `Docker Compose version v2…`. Se der erro, veja a [secção 11](#11-problemas-comuns).

> **Linux:** se o `docker` pedir `sudo`, junte o seu utilizador ao grupo `docker`
> (`sudo usermod -aG docker $USER`) e volte a entrar na sessão.

### 1.2 Obter o código

```bash
git clone https://github.com/antoniotecadev/SiloWatch.git
cd SiloWatch
```

(Ou descarregue o ZIP do repositório, extraia-o e abra um terminal dentro da pasta.)

### 1.3 Arrancar

O mesmo comando em Windows, macOS e Linux:

```bash
docker compose up --build
```

- **Na primeira vez demora 5 a 10 minutos:** descarrega as imagens, compila a API, o gateway e o frontend,
  cria a base de dados e gera 4 dias de histórico de demonstração.
- **Está pronto quando** o log mostrar `web-1 | ✓ Ready` e `api-1 | Now listening on: http://[::]:8080`.
- Não precisa de criar nenhum ficheiro de configuração: sem `.env`, usam-se os valores de demonstração.
  (Para instalar num servidor, veja a [secção 5](#5-configuração).)

> **Mac com chip Apple (M1–M4):** o SQL Server não tem versão para ARM e corre em emulação. Funciona sem
> configurar nada (a opção *Use Rosetta* do Docker Desktop, ligada por omissão, torna-o mais rápido).

Para correr em segundo plano e libertar o terminal, use `docker compose up --build -d`. Para ver os logs
depois: `docker compose logs -f api`.

### 1.4 Abrir

| O quê | Endereço |
| --- | --- |
| **Dashboard** (comece aqui) | <http://localhost:3000> |
| Caixa de email de testes (todos os emails dos alertas) | <http://localhost:8025> |
| API, com documentação interactiva | <http://localhost:8080/scalar> |

Para ver o dashboard num telemóvel na mesma rede, use `http://<IP-do-computador>:3000`.

### 1.5 Utilizadores de demonstração

Todos com a palavra-passe **`SiloWatch!2026`**:

| Email | Perfil | Vê | Pode |
| --- | --- | --- | --- |
| `gestor@moagem-exemplo.ao` | Gestor | Benguela e Lobito | parâmetros, lotes, tratar alertas, decidir arejamento |
| `operador@moagem-exemplo.ao` | Operador | **só Benguela** | tratar alertas, decidir arejamento |
| `director@moagem-exemplo.ao` | Director | Benguela e Lobito | só ler |
| `tecnico@tecnimil-exemplo.ao` | Técnico (TECNIMIL) | todas | gateways, conectores, **botões de demonstração** |
| `admin@silowatch.local` | Administrador | todas | tudo, incluindo utilizadores |

Os dados são fictícios: uma **moagem de milho em Benguela** (4 silos de 1 000 t, 192 sensores, um gateway
com o simulador) e um **armazém de trigo no Lobito** (2 silos, sem gateway). Preços e limites são ilustrativos.

### 1.6 Parar e recomeçar

```bash
docker compose stop          # pára tudo; os dados ficam guardados
docker compose up -d         # volta a arrancar (rápido, sem compilar)
docker compose down -v       # apaga TUDO (base de dados incluída) para recomeçar do zero
```

---

## 2. Guião da demonstração

Uma história de cerca de 10 minutos que passa por todas as funcionalidades. Sugestão: duas janelas do
browser lado a lado (uma normal e uma privada), para ver o tempo real.

**1. O painel.** Entre como `gestor@moagem-exemplo.ao`. Vê as duas unidades e os 6 silos em **Normal**, o
stock de cada um, **0 Kz em risco** e o gateway de Benguela **online**.

**2. O problema nasce.** Na **outra janela**, entre como `tecnico@tecnimil-exemplo.ao`, abra o **Silo S3** e,
no cartão **Demonstração**, carregue em **Ponto quente (6 dias)**. (O simulador "viaja no tempo": encena
uma subida de 0,8 °C/dia que começou há 6 dias.)

- No **mapa de calor**, o sensor S3.C2.N4 fica âmbar, ainda **abaixo do limite crítico** de 32 °C.
- Na janela do gestor, **sem recarregar**, aparece um aviso e o S3 passa a **Atenção** (tempo real).

**3. A detecção antecipada.** Toque no sensor S3.C2.N4. O gráfico mostra a subida, as linhas de 28 °C e
32 °C e a **previsão** a tracejado: "crítico previsto em ~4 dias". O SCADA tradicional ainda não teria dito nada.

**4. O email.** Abra <http://localhost:8025>: chegou o alerta ao gestor e ao operador, em português, com a
explicação, os valores, **o grão e os kwanzas em risco** e o que fazer.

**5. Quanto está em risco.** Volte ao painel: o S3 mostra cerca de **17 t e 4,7 milhões de Kz em risco**
(uma estimativa, e o ecrã diz isso). A unidade soma os silos.

**6. A decisão.** Menu **Decidir**:

- **Arejamento.** Com a meteorologia **real** de Benguela, a resposta costuma ser "não arejar": o ar está
  mais quente e húmido do que o grão, e o sistema explica porquê. Como técnico, carregue em **Usar previsão de
  demonstração**: aparece a janela recomendada ("arejar hoje das 23h00 às 08h00, 135 kWh"), marcada a verde.
  O operador pode **Aceitar** e depois **Marcar executada**.
- **Ordem de escoamento.** O **S3 em primeiro**, com a justificação ("ponto quente no cabo 2 a subir
  0,9 °C/dia, crítico previsto em 3,5 dias…"); os outros desempatados pela humidade do grão à entrada.

**7. Piora.** Como técnico, carregue em **Ponto quente piora (8 dias)**. O **mesmo** alerta passa a
**Crítico** (não se cria outro), com aviso vermelho e um email novo "Passou a CRÍTICO".

**8. O operador trata do alerta.** Entre como `operador@moagem-exemplo.ao` → **Alertas** → abra o alerta →
**Reconhecer** → **Resolver…** com "Arejamento" e uma descrição. O histórico mostra quem e quando.

**9. Cada um vê só o que é seu.** O operador só vê Benguela. Se colar o endereço de um silo do Lobito
(copiado da sessão do gestor), aparece **"Sem acesso"**. O Director vê tudo mas não tem botões para tratar alertas.

**10. Stock.** Como gestor, no **Silo S4**: **Registar entrada** de 600 t → recusado ("só tem 550 t livres").

**11. Resiliência (internet a falhar).** No terminal, pare a API durante 2 ou 3 minutos e volte a ligá-la:

```bash
docker compose stop api
docker compose start api
```

Entretanto, o gateway continua a ler os sensores e guarda tudo num ficheiro local. Quando a API volta, envia
tudo por ordem (`docker compose logs gateway` mostra "Lote enviado… faltam 0"), e o gráfico de qualquer
sensor fica sem buracos.

**12. No fim**, como técnico: **Repor silo saudável** no S3 e **Usar meteorologia real**.

> **Escalonamento em minutos (opcional).** Um alerta crítico que ninguém reconhece vai ao Gestor ao fim de
> 2 h e ao Director ao fim de 6 h. Para ver isto em minutos, descomente as três linhas `Escalonamento__…` do
> serviço `api` no `docker-compose.yml`, faça `docker compose up -d`, crie um Crítico (passo 7) e espere sem
> reconhecer: os emails "ESCALONAMENTO" chegam ao Mailpit ao fim de 2 e 4 minutos.

---

## 3. O que o SiloWatch faz

| Área | Funcionalidades |
| --- | --- |
| **Aquisição** (semana 2) | Gateway na fábrica (simulador ou OPC UA real), só leitura e só ligações de saída. Guarda em disco sem internet e reenvia por ordem, sem duplicar. Chave por gateway, revogável. |
| **Análise** (semana 3) | Estado de cada sensor: limite absoluto (RN-01), velocidade de subida por regressão linear (RN-02), comparação com os vizinhos (RN-03), sensor avariado (RN-04). Índice de risco 0–100 do silo (RN-05). |
| **Alertas** (semanas 3 e 6) | Explicação em português, ciclo de vida (novo → reconhecido → em tratamento → resolvido), sem repetição, resolução automática ao fim de 24 h normais. Email (SMS e WhatsApp simulados). **Escalonamento**: Crítico sem reconhecimento vai ao Gestor (2 h) e ao Director (6 h). |
| **Dashboard** (semana 4) | Painel multi-unidade, mapa de calor cabos × níveis, gráfico com limites e previsão, tempo real. Login, 5 perfis, cada pessoa só vê as suas unidades. Funciona no telemóvel. |
| **Decisão** (semana 5) | Lotes e stock; toneladas e **kwanzas em risco**; **quando arejar**, com a meteorologia real (Open-Meteo) e a energia em kWh; **ordem de escoamento** com justificação. |

Cada semana tem um documento com o detalhe, os passos e as decisões: [SEMANA-1](SEMANA-1.md),
[SEMANA-2](SEMANA-2.md), [SEMANA-3](SEMANA-3.md), [SEMANA-4](SEMANA-4.md), [SEMANA-5](SEMANA-5.md),
[SEMANA-6](SEMANA-6.md).

---

## 4. Desenvolver (sem Docker para a aplicação)

Para alterar o código, corra a API, o gateway e o frontend directamente na máquina. O Docker continua a ser
usado para o SQL Server e o Mailpit.

### 4.1 Instalar

| | Versão | Confirmar |
| --- | --- | --- |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10 | `dotnet --version` → `10.x` |
| [Node.js](https://nodejs.org/) | 22 LTS | `node --version` → `v22.x` |
| Docker | (secção 1.1) | `docker compose version` |
| Ferramenta do EF Core (só para criar migrações) | 10.0.15 | `dotnet tool install --global dotnet-ef --version 10.0.15` |

### 4.2 Arrancar (4 terminais, todos a partir da pasta do projecto)

```bash
# Terminal 1: base de dados e caixa de email
docker compose up -d sqlserver mailpit

# Terminal 2: API (aplica as migrações e cria os dados de demonstração)  → http://localhost:5080/scalar
dotnet run --project src/SiloWatch.Api

# Terminal 3: gateway (leituras do simulador de minuto a minuto)
dotnet run --project src/SiloWatch.Gateway

# Terminal 4: frontend  → http://localhost:3000
cd web
npm install
npm run dev
```

Na primeira vez, copie também a configuração do frontend (o endereço da API):

| Linux / macOS | Windows (PowerShell) |
| --- | --- |
| `cp web/.env.example web/.env.local` | `Copy-Item web/.env.example web/.env.local` |

Em desenvolvimento não é preciso mais nada: as chaves de demonstração estão nos `appsettings.Development.json`
(só servem para o computador local).

### 4.3 Mudar uma configuração sem editar ficheiros

Qualquer valor dos `appsettings.json` pode vir de uma variável de ambiente, com `__` no lugar de `:`.
Exemplo, para o escalonamento em minutos:

| Linux / macOS (bash, zsh) | Windows (PowerShell) |
| --- | --- |
| `Escalonamento__MinutosGestor=2 dotnet run --project src/SiloWatch.Api` | `$env:Escalonamento__MinutosGestor="2"; dotnet run --project src/SiloWatch.Api` |

### 4.4 Comandos úteis

```bash
dotnet build                                  # compila tudo
dotnet test                                   # 201 testes (precisa do Docker a correr)
dotnet run --project src/SiloWatch.Gateway -- testar    # testa a ligação de cada conector e mostra um valor
cd web && npm run lint && npm run build       # verifica e compila o frontend

# Nova migração da base de dados
dotnet ef migrations add NomeDaMigracao --project src/SiloWatch.Infrastructure \
  --startup-project src/SiloWatch.Api --output-dir Persistencia/Migracoes
```

(No PowerShell, escreva o comando `dotnet ef …` numa só linha, sem as `\`.)

---

## 5. Configuração

### 5.1 Para testar no próprio computador

Nada a configurar. O `docker-compose.yml` traz valores de demonstração para tudo.

### 5.2 Para instalar num servidor

Crie um `.env` a partir do exemplo e **mude todos os valores**:

| Linux / macOS | Windows (PowerShell) |
| --- | --- |
| `cp .env.example .env` | `Copy-Item .env.example .env` |

| Variável | Para que serve |
| --- | --- |
| `SQL_SA_PASSWORD` | Palavra-passe do SQL Server (8+ caracteres, com maiúsculas, minúsculas, números e símbolos) |
| `SILOWATCH_JWT_CHAVE` | Chave secreta dos tokens de sessão (32+ caracteres aleatórios) |
| `SILOWATCH_CHAVE_GATEWAY` | Chave do gateway de demonstração (32+ caracteres) |
| `SILOWATCH_DEMO_PALAVRA_PASSE` | Palavra-passe dos utilizadores de demonstração |
| `SILOWATCH_CARREGAR_DEMO` / `SILOWATCH_GERAR_HISTORICO` | `true` para dados e histórico de demonstração; `false` para uma instalação vazia |
| `SILOWATCH_BOOTSTRAP_ADMIN_EMAIL` / `SILOWATCH_BOOTSTRAP_ADMIN_NOME` / `SILOWATCH_BOOTSTRAP_ADMIN_PALAVRA_PASSE` | Credenciais temporárias para criar o primeiro administrador numa base sem utilizadores |

> A palavra-passe do SQL Server fica gravada na base de dados no primeiro arranque. Se a mudar depois,
> recrie a base de dados com `docker compose down -v` (apaga os dados).

### 5.3 Instalação sem dados de demonstração

1. Copie `.env.example` para `.env`, defina `SILOWATCH_CARREGAR_DEMO=false` e
   `SILOWATCH_GERAR_HISTORICO=false`.
2. Preencha `SILOWATCH_BOOTSTRAP_ADMIN_EMAIL`, `SILOWATCH_BOOTSTRAP_ADMIN_NOME` e
   `SILOWATCH_BOOTSTRAP_ADMIN_PALAVRA_PASSE` com os dados do administrador inicial. A palavra-passe deve ter
   pelo menos 8 caracteres, maiúsculas, minúsculas, números e símbolos. Mantenha o `.env` fora do Git.
3. Se pretende apagar uma base de dados já existente e começar mesmo do zero, execute:

   ```bash
   docker compose down -v
   ```

   **Atenção:** este comando apaga permanentemente os dados do SQL Server e o buffer persistente do gateway.
   Não o execute se precisar de conservar qualquer dado.
4. Inicie os serviços sem o gateway simulador:

   ```bash
   docker compose up --build -d sqlserver mailpit api web
   ```

5. Entre no dashboard com o email e a palavra-passe definidos. Depois de confirmar o acesso, remova as três
   variáveis `SILOWATCH_BOOTSTRAP_ADMIN_*` do `.env` e recrie a API para retirar a palavra-passe do contentor:

   ```bash
   docker compose up -d --force-recreate api
   ```

O administrador só é criado quando a tabela de utilizadores está vazia; arranques seguintes não substituem
nem recriam essa conta. Se a base estiver vazia e as credenciais de bootstrap não estiverem completas, a API
falha explicitamente no arranque. Sem o gateway simulador não haverá leituras até configurar e ligar um gateway
real; os cadastros e o stock podem ser feitos pela API em `/scalar`.

Em produção, sirva o dashboard por **HTTPS** (atrás de um proxy como o Caddy ou o Nginx) e defina
`COOKIE_SEGURO=true` no serviço `web`.

### 5.4 Referência (API, `src/SiloWatch.Api/appsettings*.json`)

| Chave | Omissão | Para que serve |
| --- | --- | --- |
| `ConnectionStrings:SiloWatch` | SQL Server local | Ligação à base de dados (use `127.0.0.1` e não `localhost`) |
| `BaseDados:AplicarMigracoesNoArranque` / `CarregarDadosDemonstracao` | `true` | Cria e actualiza a base de dados e os dados de demonstração no arranque |
| `BootstrapAdmin:Email` / `Nome` / `PalavraPasse` | — | Dados opcionais do primeiro administrador; usados apenas se ainda não existir nenhum utilizador |
| `Demo:GerarHistoricoInicial` | `true` em dev | Gera 96 h de leituras com o simulador (o motor precisa de 72 h) |
| `Demo:PalavraPasse` | — | Palavra-passe dos utilizadores de demonstração (sem ela, não são criados) |
| `Jwt:Chave` | — | Chave dos tokens (obrigatória: sem ela a API não arranca) |
| `Analise:IntervaloMinutos` | `60` | Ronda de análise de todos os silos (além disso, corre a cada lote recebido) |
| `Email:Servidor` / `Email:Porta` | vazio / `1025` | SMTP dos alertas (vazio = emails só no log) |
| `Meteorologia:Fonte` | `Real` | `Real` (Open-Meteo) ou `Demonstracao`; pode mudar-se no ecrã |
| `Escalonamento:MinutosGestor` / `MinutosDirector` | `120` / `360` | RN-11: alerta Crítico não reconhecido vai ao Gestor e ao Director |

O gateway configura-se na secção `Gateway` de `src/SiloWatch.Gateway/appsettings.json` (endereço da API,
chave, intervalos, retenção, pasta do buffer). O detalhe está no [SEMANA-2.md](SEMANA-2.md).

---

## 6. Arquitectura

```
   FÁBRICA DO CLIENTE (rede OT)                     SERVIDOR CENTRAL
 ┌──────────────────────────────────┐          ┌─────────────────────────────────────┐
 │  Fontes de dados                 │          │  API ASP.NET Core                   │
 │  Simulador · OPC UA              │          │   /api/gateway/*  ← chave X-Api-Key │
 │            │ só leitura          │  HTTPS   │   /api/*          ← utilizadores    │
 │            ▼                     │ ───────► │  SQL Server                         │
 │  Gateway (.NET Worker Service)   │  só de   │  Motor de análise → alertas, email  │
 │  recolhe → buffer SQLite → envia │  dentro  │  Arejamento · risco Kz · escoamento │
 └──────────────────────────────────┘ para fora│            ▲                        │
                                               │  Dashboard Next.js (BFF + SSE)      │
                                               └─────────────────────────────────────┘
```

**Garantias:** só leitura na fábrica (RNF-01); só ligações de saída (RNF-02); nada se perde, porque o gateway
só apaga depois de a API confirmar (RF-08); nada se duplica, porque a chave primária é (SensorId, DataHora)
(RNF-07); regras de negócio sem dependências e testáveis em milissegundos (RNF-14).

```
SiloWatch.slnx
├─ src/
│  ├─ SiloWatch.Domain          Entidades e regras (motor de análise, arejamento, risco, escoamento). Zero dependências.
│  ├─ SiloWatch.Application     Casos de uso.
│  ├─ SiloWatch.Infrastructure  EF Core + SQL Server, Identity, email, Open-Meteo.
│  ├─ SiloWatch.Connectors      Simulador e conector OPC UA (só leitura).
│  ├─ SiloWatch.Contracts       JSON trocado entre o gateway e a API.
│  ├─ SiloWatch.Api             API (minimal APIs), autenticação, trabalhos de fundo.
│  └─ SiloWatch.Gateway         Worker Service da fábrica.
├─ web/                         Dashboard Next.js 16 (Tailwind, shadcn/ui).
├─ tests/                       Domínio, gateway e integração (API + SQL Server reais).
├─ docker/opcua/                Servidor OPC UA de simulação.
└─ docs/adr/                    Decisões de arquitectura.
```

| Contentor | Porta | O que é |
| --- | --- | --- |
| `web` | 3000 | Dashboard (fala com a API pela rede interna do Docker) |
| `api` | 8080 | API, motor de análise, alertas, meteorologia |
| `gateway` | — | Simula o computador da fábrica (só faz ligações de saída) |
| `sqlserver` | 1433 (só local) | Base de dados |
| `mailpit` | 8025 (só local) | Caixa de email de testes |
| `opcua` (opcional) | 50000 (só local) | Servidor OPC UA de simulação: `docker compose --profile opcua up -d opcua` |

---

## 7. API

Documentação interactiva em `/scalar`, OpenAPI em `/openapi/v1.json`, exemplos em
[SiloWatch.Api.http](src/SiloWatch.Api/SiloWatch.Api.http). Todas as rotas, excepto o login e as do gateway,
exigem um token: `POST /api/auth/login` → `Authorization: Bearer <token>` (no Scalar, em **Authentication**).

| Grupo | Rotas principais |
| --- | --- |
| Autenticação e utilizadores | `POST /api/auth/login`, `GET /api/auth/eu`, `GET/POST/PUT /api/utilizadores` |
| Cadastros | `/api/clientes`, `/api/clientes/{id}/unidades`, `/api/unidades/{id}/silos`, `/api/silos/{id}`, `/api/tipos-grao`, `/api/silos/{id}/parametros` |
| Aquisição | `/api/unidades/{id}/gateways`, `/api/gateways/{id}`, `/api/conectores/{id}/...` (configuração, mapeamentos, CSV) |
| Gateway (chave `X-Api-Key`) | `GET /api/gateway/configuracao`, `POST /api/gateway/leituras` |
| Leituras e dashboard | `/api/sensores/{id}/leituras`, `/api/painel`, `/api/silos/{id}/mapa`, `/api/sensores/{id}/grafico`, `/api/eventos` (SSE) |
| Análise e alertas | `/api/silos/{id}/analise`, `/api/unidades/{id}/analise`, `/api/alertas`, `/api/alertas/{id}/reconhecer`, `/tratamento`, `/resolver` |
| Decisão | `/api/silos/{id}/lotes`, `/api/silos/{id}/saidas`, `/api/unidades/{id}/meteorologia`, `/api/unidades/{id}/arejamento`, `/api/silos/{id}/arejamento/decisoes`, `/api/escoamento` |
| Demonstração (Técnico) | `POST/DELETE /api/demo/silos/{id}/cenario`, `PUT /api/demo/meteorologia` |

Erros: regra de negócio **400** (explicação em português), sem sessão **401**, sem permissão ou sem acesso à
unidade **403**, não existe **404**, envio em conflito **409**.

---

## 8. Testes

```bash
dotnet test          # precisa do Docker a correr (os testes de integração arrancam um SQL Server)
```

| Projecto | Testes | O que prova |
| --- | --- | --- |
| `SiloWatch.Domain.Tests` | 144 | Regras do domínio: motor de análise com o simulador verdadeiro (sem falsos alarmes; ponto quente apanhado antes do limite), alertas, lotes, arejamento, risco, escoamento, escalonamento |
| `SiloWatch.Gateway.Tests` | 9 | Store and forward: sem internet nada se apaga; reenvio por ordem e sem duplicar |
| `SiloWatch.Api.Tests` | 48 | A API real com um SQL Server real: autenticação, 403 por perfil e por unidade, ingestão idempotente, alerta → email → Crítico, tempo real, kwanzas em risco, escoamento, arejamento, escalonamento |

O GitHub Actions ([ci.yml](.github/workflows/ci.yml)) corre os testes e compila o frontend em cada `push`.

---

## 9. Segurança

- **Só leitura e só saída:** nenhum conector escreve em equipamentos; o gateway só faz ligações de saída.
- **Gateways:** chave aleatória de 256 bits por gateway, guardada só como hash SHA-256, revogável.
- **Utilizadores:** ASP.NET Core Identity (hash PBKDF2, palavras-passe fortes, bloqueio de 15 min após
  5 tentativas). Cada rota exige um perfil e verifica o acesso à unidade, mesmo com o endereço escrito à mão.
- **Sessão:** o token fica num cookie httpOnly gerido pelo Next.js, e o JavaScript da página não o lê.
- **Segredos:** os valores do `docker-compose.yml` e dos `appsettings.Development.json` são **só para
  testar localmente**. Num servidor, use um `.env` próprio (secção 5.2).
- **Portas:** SQL Server, Mailpit e OPC UA só ficam acessíveis no próprio computador (`127.0.0.1`).
- **Em falta:** auditoria das alterações (RF-36) e renovação da sessão sem novo login.

---

## 10. Requisitos cobertos e decisões

| Semana | Requisitos | Documento |
| --- | --- | --- |
| 1. Fundações | RF-01 a RF-05, RF-07, RNF-01, RNF-17 | [SEMANA-1.md](SEMANA-1.md) |
| 2. Dados a fluir | RF-06, RF-08, RF-09, RF-11, RNF-02, RNF-05 a RNF-07, HU-09, HU-10 | [SEMANA-2.md](SEMANA-2.md) |
| 3. Motor de análise | RF-14 a RF-21, RN-01 a RN-05, RN-09, RN-10, HU-02, HU-11 | [SEMANA-3.md](SEMANA-3.md) |
| 4. Ver | RF-28 a RF-30, RF-34, RF-35, RNF-04, RNF-05, RNF-09, RNF-11 a RNF-13, HU-01, HU-03, HU-06, HU-12 | [SEMANA-4.md](SEMANA-4.md) |
| 5. Decidir | RF-12, RF-13, RF-23 a RF-27, RN-06 a RN-08, HU-04, HU-05, HU-07 | [SEMANA-5.md](SEMANA-5.md) |
| 6. Apresentar | RF-22 / RN-11 escalonamento (feito); relatório PDF e auditoria (por fazer) | [SEMANA-6.md](SEMANA-6.md) |

Decisões de arquitectura (ADR), em [docs/adr/](docs/adr/):
[0001](docs/adr/0001-camadas-e-dominio-sem-dependencias.md) camadas ·
[0002](docs/adr/0002-identificadores-guid-gerados-no-dominio.md) Guid no domínio ·
[0003](docs/adr/0003-projecto-contracts-entre-gateway-e-api.md) projecto Contracts ·
[0004](docs/adr/0004-autenticacao-dos-gateways-por-chave.md) chave dos gateways ·
[0005](docs/adr/0005-idempotencia-pela-chave-primaria.md) idempotência ·
[0006](docs/adr/0006-buffer-sqlite-store-and-forward.md) buffer SQLite ·
[0007](docs/adr/0007-opc-ua-biblioteca-1-5.md) OPC UA 1.5 ·
[0008](docs/adr/0008-motor-de-analise-dentro-da-api.md) motor na API ·
[0009](docs/adr/0009-notificacoes-por-canais.md) notificações ·
[0010](docs/adr/0010-frontend-nextjs-bff-e-sse.md) Next.js, BFF e SSE ·
[0011](docs/adr/0011-identity-jwt-e-acesso-por-unidade.md) Identity e acesso por unidade ·
[0012](docs/adr/0012-meteorologia-open-meteo-com-cache-e-demonstracao.md) meteorologia.

---

## 11. Problemas comuns

### Docker

| Sintoma | Solução |
| --- | --- |
| `docker: command not found` / `'docker' não é reconhecido` | O Docker não está instalado ou o terminal foi aberto antes da instalação. Instale-o (1.1) e abra um terminal novo. |
| `Cannot connect to the Docker daemon` / `open //./pipe/dockerDesktopLinuxEngine` | O Docker não está a correr. Windows/macOS: abra o Docker Desktop e espere por "Engine running". Linux: `sudo systemctl start docker`. |
| `docker-compose` funciona mas `docker compose` não | Tem o Compose antigo (v1). Instale o Docker Desktop actual ou, em Linux, o plugin: `sudo apt install docker-compose-plugin`. |
| `permission denied … docker.sock` (Linux) | `sudo usermod -aG docker $USER` e volte a entrar na sessão. |
| `ports are not available` / `address already in use` | Outra aplicação usa a porta 3000, 8080, 8025 ou 1433. Feche-a ou mude a porta da esquerda no `docker-compose.yml` (ex.: `"3001:3000"`). |
| Erro de rede ao descarregar imagens (`TLS handshake timeout`) | Ligação instável. Volte a correr `docker compose up --build`: continua de onde parou. |
| O `sqlserver` reinicia ou fica "unhealthy" | Pouca memória para o Docker. Docker Desktop → Settings → Resources → pelo menos 4 GB. |
| Mac com chip Apple: o SQL Server é muito lento a arrancar | Docker Desktop → Settings → General → active "Use Rosetta for x86_64/amd64 emulation". |
| Windows: o Docker Desktop pede o WSL 2 | Num PowerShell como administrador: `wsl --install`, reinicie o Windows e abra o Docker Desktop. |

### SiloWatch

| Sintoma | Solução |
| --- | --- |
| A página não abre logo depois do `docker compose up` | A primeira compilação demora. Espere pelo `web-1 | ✓ Ready` e pelo `api-1 | Now listening`. |
| <http://localhost:3000> mostra **outra aplicação**, ou o login dá "Não encontrado" | Outro servidor de desenvolvimento (Vite, React, Next.js…) já usa a porta 3000, e `localhost` pode chegar a ele em vez do SiloWatch. Feche-o, ou experimente <http://127.0.0.1:3000>, ou mude a porta do serviço `web` no `docker-compose.yml` para `"3001:3000"` (e `Notificacoes__UrlBase` no serviço `api` para `http://localhost:3001`, para os links dos emails). |
| Login: "A API do SiloWatch não responde" | A API ainda está a arrancar, ou parou: `docker compose logs api`. |
| Login: "Email ou palavra-passe errados" | Confirme a palavra-passe `SiloWatch!2026` (com o ponto de exclamação). Se definiu `SILOWATCH_DEMO_PALAVRA_PASSE` no `.env`, use essa. |
| `Login failed for user 'sa'` no log da API | A palavra-passe do SQL Server mudou depois de a base de dados ter sido criada. `docker compose down -v` e arranque de novo. |
| Gateway: "A API recusou a chave deste gateway (401)" | A chave do gateway mudou depois de a base de dados ter sido criada. `docker compose down -v` e arranque de novo. |
| Todos os silos em "Sem dados" | O gateway não está a enviar (`docker compose logs gateway`). Espere 1 ou 2 minutos depois do arranque. |
| Os emails não aparecem em <http://localhost:8025> | `docker compose ps` deve mostrar o `mailpit` a correr. Os envios falhados ficam registados no detalhe do alerta. |
| Arejamento: "Fonte: Demonstração (reserva: Open-Meteo indisponível)" | A API não tem acesso à internet. Funciona na mesma, com a previsão de demonstração. |
| O indicador "Tempo real" fica vermelho | A ligação de eventos caiu (API reiniciada?). Volta a ligar sozinha. |
| Quero recomeçar com os dados de demonstração iniciais | `docker compose down -v` e depois `docker compose up --build`. |

### Desenvolvimento

| Sintoma | Solução |
| --- | --- |
| `NETSDK1045` ou erro sobre `net10.0` | Instale o .NET SDK 10. |
| `dotnet build` falha com "file is locked" | A API ou o gateway estão a correr (`dotnet run`). Pare-os com Ctrl+C. |
| Timeout ao ligar ao SQL Server com `localhost` | Use `127.0.0.1`: `localhost` pode resolver para IPv6 e o Docker publica em IPv4. |
| `dotnet ef`: "You must install .NET" (Windows) | Defina `DOTNET_ROOT` com a pasta do .NET (`C:\Users\<utilizador>\AppData\Local\Microsoft\dotnet` se foi instalado só para o utilizador) e reabra o terminal. |
| Testes da API: "Docker is either not running" | Os testes de integração precisam do Docker a correr. |
| `npm run dev`: a página diz que a API não responde | Confirme `SILOWATCH_API_URL=http://localhost:5080` em `web/.env.local` e que a API está a correr. |
