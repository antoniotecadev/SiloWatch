# SiloWatch

**Plataforma de decisão para armazenamento de grão.** Lê os sensores de temperatura dos silos, de
qualquer marca e sem nunca escrever na rede da fábrica, prevê pontos quentes, recomenda o arejamento
e indica que silo escoar primeiro, em toneladas e kwanzas.

O SiloWatch é uma camada de decisão no **nível 3 da pirâmide ISA-95**. Não substitui sensores, PLCs
nem o WinCC: lê os dados que eles já produzem e acrescenta análise, recomendação e visão de negócio.

> Estado: **semana 3 de 6** concluída. Os dados fluem da fábrica (simulada ou OPC UA real) até à base
> de dados central, sem perdas quando a internet falha, e o motor de análise transforma-os em estado de
> cada sensor, índice de risco de cada silo e alertas por email. O dashboard chega na semana 4.

---

## Índice

1. [Arquitectura](#1-arquitectura)
2. [Projectos da solução](#2-projectos-da-solução)
3. [Como os dados fluem](#3-como-os-dados-fluem)
4. [Arrancar](#4-arrancar)
5. [Configuração](#5-configuração)
6. [API](#6-api)
7. [Testes](#7-testes)
8. [Segurança](#8-segurança)
9. [Requisitos cobertos](#9-requisitos-cobertos)
10. [Decisões de arquitectura (ADR)](#10-decisões-de-arquitectura-adr)
11. [Problemas comuns](#11-problemas-comuns)

---

## 1. Arquitectura

A solução tem duas partes, instaladas em sítios diferentes:

```
   FÁBRICA DO CLIENTE (rede OT)                     SERVIDOR CENTRAL (VPS)
 ┌──────────────────────────────────┐          ┌─────────────────────────────────────┐
 │  Fontes de dados                 │          │  API ASP.NET Core                   │
 │  Simulador · OPC UA · (S7,       │          │   /api/gateway/*  ← chave X-Api-Key │
 │  Modbus e CSV na versão 2)       │          │   /api/*          ← técnicos, gestão│
 │            │ só leitura          │          │            │                        │
 │            ▼                     │  HTTPS   │            ▼                        │
 │  Gateway (.NET Worker Service)   │ ───────► │  SQL Server                         │
 │  recolhe → buffer SQLite → envia │  só de   │  cadastros · leituras · gateways    │
 │                                  │  dentro  │            │                        │
 └──────────────────────────────────┘ para fora│            ▼                        │
                                               │  Motor de análise → alertas, email  │
                                               │  Dashboard Blazor (semana 4)        │
                                               └─────────────────────────────────────┘
```

**Regras que a arquitectura garante:**

- **Só leitura (RNF-01).** A interface `IConectorLeitura` não tem nenhum método de escrita. O conector
  OPC UA só usa o serviço `Read`.
- **Só ligações de saída (RNF-02).** O gateway contacta a API, e nunca o contrário. Nada entra na rede
  da fábrica.
- **Nada se perde (RF-08, RNF-06).** O gateway guarda cada leitura em disco e só a apaga depois de a
  API confirmar que a recebeu.
- **Nada se duplica (RNF-07).** A chave primária `(SensorId, DataHora)` torna o envio idempotente:
  reenviar um lote não cria leituras repetidas.
- **Camadas (RNF-14).** O domínio não depende de nada (nem de SQL Server, nem de HTTP), por isso as
  regras testam-se em milissegundos. As regras de análise (RN-01 a RN-05) são funções puras do domínio.

---

## 2. Projectos da solução

```
SiloWatch.slnx
├─ src/
│  ├─ SiloWatch.Domain          Entidades, regras de negócio e motor de análise. Zero dependências.
│  ├─ SiloWatch.Application     Casos de uso (cadastros, gateways, ingestão, leituras, análise, alertas).
│  ├─ SiloWatch.Infrastructure  EF Core + SQL Server, migrações, dados de demonstração.
│  ├─ SiloWatch.Connectors      IConectorLeitura, simulador e conector OPC UA.
│  ├─ SiloWatch.Contracts       Objectos trocados entre o gateway e a API (JSON).
│  ├─ SiloWatch.Api             API ASP.NET Core (minimal APIs), OpenAPI + Scalar.
│  └─ SiloWatch.Gateway         Worker Service que corre na fábrica.
├─ tests/
│  ├─ SiloWatch.Domain.Tests    Domínio, motor de análise, alertas, simulador e conectores.
│  ├─ SiloWatch.Gateway.Tests   Store and forward: buffer, envio, recolha.
│  └─ SiloWatch.Api.Tests       Integração: API real + SQL Server real (Testcontainers).
├─ docker/opcua/                Nós do servidor OPC UA de simulação.
└─ docs/adr/                    Decisões de arquitectura.
```

Dependências entre projectos (as setas apontam para quem é usado):

```
Api ──► Application ──► Domain
 │          │
 │          └─► Contracts ──► Connectors
 └─► Infrastructure ──► Application

Gateway ──► Contracts ──► Connectors          (o gateway não conhece o domínio nem o SQL Server)
```

| Projecto | Equivalente em NestJS | Pastas principais |
| --- | --- | --- |
| Domain | entidades com regras, sem decorators de ORM | `Entidades/`, `Parametros/`, `Comum/` |
| Application | `*.service.ts` + DTOs | `Cadastros/`, `Gateways/`, `Ingestao/`, `Leituras/` |
| Infrastructure | configuração do Prisma/TypeORM | `Persistencia/Configuracoes/`, `Persistencia/Migracoes/` |
| Contracts | um pacote partilhado de DTOs | `Ingestao.cs`, `Configuracao.cs`, `ApiGateway.cs` |
| Api | `main.ts` + controllers + guards + filters | `Endpoints/`, `Autenticacao/` |
| Gateway | uma app standalone com `@nestjs/schedule` | `Trabalho/`, `Armazenamento/`, `Conectores/`, `Servidor/` |

---

## 3. Como os dados fluem

```
 1. RecolhaWorker (de 10 em 10 min)
    └─ para cada conector activo: LerAsync(endereços) → LeituraBruta
       └─ endereço → SensorId (mapeamentos vindos da API) → buffer SQLite

 2. EnvioWorker (contínuo)
    └─ buffer: lote das leituras mais antigas (500)
       └─ POST /api/gateway/leituras  (X-Api-Key)
          ├─ OK          → apaga o lote do buffer e segue para o próximo
          └─ sem ligação → mantém tudo; tenta de novo em 5 s, 10 s, 20 s ... até 5 min

 3. API: IngestaoService
    └─ valida (sensor da unidade do gateway? data no futuro? valor numérico?)
       └─ salta as que já existem (idempotência) → grava → actualiza Sensor.UltimaLeituraEm
          └─ põe o silo na fila de análise

 4. MotorAnaliseWorker (a cada lote e de hora a hora)
    └─ leituras das últimas 72 h → RN-04 avariado? → RN-01, RN-02, RN-03 → estado de cada sensor
       └─ RN-05 índice de risco do silo → alertas (novos ou actualizados) → email / SMS / WhatsApp
```

O gateway pede a sua configuração (`GET /api/gateway/configuracao`) de 5 em 5 minutos e guarda uma
cópia em `configuracao.json`. Assim continua a recolher mesmo que arranque sem internet. É também por
aqui que um técnico activa conectores, muda mapeamentos ou liga cenários do simulador sem ir à fábrica.

---

## 4. Arrancar

### Pré-requisitos

- .NET SDK 10
- Docker Desktop (ou Docker Engine)
- Ferramenta do EF Core, na **mesma versão** do EF do projecto: `dotnet tool install --global dotnet-ef --version 10.0.15`

### A) Desenvolvimento (API e gateway com `dotnet run`)

```bash
# 1. Base de dados e caixa de email de testes (uma vez)
cp .env.example .env
docker compose up -d sqlserver mailpit           # emails dos alertas em http://localhost:8025

# 2. API (aplica as migrações e cria os dados de demonstração no arranque)
dotnet run --project src/SiloWatch.Api          # http://localhost:5080/scalar

# 3. Gateway, noutro terminal
dotnet run --project src/SiloWatch.Gateway
```

Em desenvolvimento, o gateway lê de 60 em 60 segundos e usa a chave de demonstração definida em
`appsettings.Development.json` (a mesma nos dois projectos). Os dados de demonstração são:

- **Moagem de Benguela**: 4 silos de milho (S1–S4), com 6 cabos × 8 níveis = 48 sensores cada, e o
  "Gateway Benguela" com dois conectores: o **Simulador** (activo, com os 192 sensores) e um **OPC UA**
  (inactivo, para o teste com o servidor de simulação).
- **Armazém do Lobito**: 2 silos de trigo (L1, L2), sem gateway (é um exercício da semana 2).

Para testar os conectores sem arrancar a recolha:

```bash
dotnet run --project src/SiloWatch.Gateway -- testar
```

### B) Tudo em contentores (como na VPS)

```bash
docker compose up --build     # SQL Server + API (http://localhost:8080/scalar) + gateway + Mailpit (http://localhost:8025)
```

O `.env` tem de ter `SILOWATCH_CHAVE_GATEWAY` (ver `.env.example`).

### C) Servidor OPC UA de simulação

```bash
docker compose --profile opcua up -d opcua    # opc.tcp://localhost:50000
```

É o OPC PLC da Microsoft, com os 48 sensores do silo S4 definidos em
[docker/opcua/silo-s4.json](docker/opcua/silo-s4.json). Os passos para ligar o conector estão no
[SEMANA-2.md](SEMANA-2.md#experimentar-o-conector-opc-ua-real).

### Criar uma migração nova

```bash
dotnet ef migrations add NomeDaMigracao \
  --project src/SiloWatch.Infrastructure \
  --startup-project src/SiloWatch.Api \
  --output-dir Persistencia/Migracoes
```

---

## 5. Configuração

Qualquer valor pode vir do `appsettings.json` ou de uma variável de ambiente, em que `__` substitui
`:` (por exemplo, `Gateway__ChaveApi`). As variáveis de ambiente têm prioridade.

### API (`src/SiloWatch.Api/appsettings*.json`)

| Chave | Para que serve |
| --- | --- |
| `ConnectionStrings:SiloWatch` | Ligação ao SQL Server. Use `127.0.0.1` e não `localhost` (ver secção 11) |
| `BaseDados:AplicarMigracoesNoArranque` | Aplica as migrações pendentes no arranque |
| `BaseDados:CarregarDadosDemonstracao` | Cria o cliente, os silos e o gateway de demonstração, se não existirem |
| `Demo:ChaveGateway` | Chave do "Gateway Benguela" de demonstração (32+ caracteres) |
| `Demo:GerarHistoricoInicial` | Gera 96 h de leituras com o simulador para os silos sem histórico completo (o motor precisa de 72 h) |
| `Analise:Activo` / `Analise:IntervaloMinutos` | Liga o motor; intervalo da ronda de todos os silos (60 min; além disso corre a cada lote) |
| `Email:Servidor`, `Email:Porta`, `Email:Remetente` | SMTP dos alertas. Vazio = emails só no log. Na demonstração, o Mailpit (`localhost:1025`) |
| `Notificacoes:Destinatarios` | Quem recebe os alertas (nome, perfil Gestor/Operador/Director/Tecnico, email, telefone) |
| `Notificacoes:UrlBase` | Endereço da API, para a ligação no email |

### Gateway (`src/SiloWatch.Gateway/appsettings*.json`, secção `Gateway`)

| Chave | Omissão | Para que serve |
| --- | --- | --- |
| `UrlServidor` | `http://localhost:5080` | Endereço da API |
| `ChaveApi` | — | Chave devolvida pela API ao criar o gateway (obrigatória) |
| `IntervaloRecolhaSegundos` | 600 | De quanto em quanto tempo se lêem os sensores |
| `IntervaloConfiguracaoSegundos` | 300 | De quanto em quanto tempo se pede a configuração à API |
| `IntervaloSinalVidaSegundos` | 60 | Sinal de vida quando não há leituras para enviar |
| `TamanhoLote` | 500 | Leituras por pedido HTTP (máximo 5000) |
| `RetencaoDias` | 30 | Leituras mais antigas são descartadas do buffer (RNF-06 pede ≥ 7) |
| `PastaDados` | `dados-gateway` | Buffer SQLite, cópia da configuração e certificados OPC UA |
| `SimularSemLigacao` | false | **Demonstração:** finge que a internet caiu. Pode mudar-se a quente |

A configuração é validada no arranque: com uma chave em falta ou um intervalo fora dos limites, o
gateway não arranca e explica porquê.

### Configuração de cada conector (JSON guardado na API)

```jsonc
// Simulador
{ "semente": 42, "temperaturaBase": 24, "amplitudeDiaria": 1.5, "ruido": 0.15,
  "cenarios": [ { "tipo": "PontoQuente", "endereco": "S3.C2.N4",
                  "inicio": "2026-11-23T08:00:00Z", "velocidadeGrausDia": 0.8 } ] }

// OPC UA
{ "url": "opc.tcp://192.168.0.20:4840", "usarSeguranca": true,
  "aceitarCertificadosNaoConfiaveis": false, "utilizador": "leitura", "palavraPasse": "..." }
```

Cenários do simulador: `PontoQuente`, `SensorAvariado` (`avaria`: `SemSinal`, `ValorParado`,
`ValoresAbsurdos`) e `MigracaoHumidade` (com `silo` opcional).

---

## 6. API

A documentação interactiva está em `/scalar` e o documento OpenAPI em `/openapi/v1.json`. Os exemplos
prontos a usar estão em [src/SiloWatch.Api/SiloWatch.Api.http](src/SiloWatch.Api/SiloWatch.Api.http).

| Grupo | Rotas principais |
| --- | --- |
| Cadastros | `GET/POST /api/clientes`, `/api/clientes/{id}/unidades`, `/api/unidades/{id}/silos`, `GET /api/silos/{id}`, `/api/tipos-grao`, `/api/silos/{id}/parametros/{chave}` |
| Simulador (pré-visualização) | `GET /api/silos/{id}/simulacao/agora`, `GET /api/silos/{id}/simulacao/serie` |
| Aquisição | `GET/POST /api/unidades/{id}/gateways`, `GET /api/gateways/{id}`, `POST /api/gateways/{id}/chave`, `/activar`, `/desactivar`, `POST /api/gateways/{id}/conectores`, `PUT /api/conectores/{id}/configuracao`, `/activar`, `/desactivar`, `GET/PUT /api/conectores/{id}/mapeamentos`, `POST .../mapeamentos/csv`, `POST .../mapeamentos/automatico` |
| Leituras | `GET /api/sensores/{id}/leituras?desde&ate`, `GET /api/silos/{id}/leituras/actuais` |
| Gateway (com `X-Api-Key`) | `GET /api/gateway/configuracao`, `POST /api/gateway/leituras` |
| Análise | `GET /api/unidades/{id}/analise`, `GET/POST /api/silos/{id}/analise` |
| Alertas | `GET /api/alertas?estado&unidadeId&siloId&categoria`, `GET /api/alertas/{id}`, `POST /api/alertas/{id}/reconhecer`, `/tratamento`, `/resolver` |
| Demonstração | `POST /api/demo/silos/{id}/cenario` (ponto quente, avaria, migração, já com dias de histórico), `DELETE /api/demo/silos/{id}/cenario` |

Erros: uma regra de negócio violada responde **400** com a explicação em português (formato
ProblemDetails); um recurso inexistente responde **404**; uma chave de gateway inválida responde
**401**; um envio em conflito com outro responde **409**, e o gateway tenta de novo.

---

## 7. Testes

```bash
dotnet test        # precisa do Docker a correr (os testes da API usam um SQL Server em contentor)
```

| Projecto | O que prova |
| --- | --- |
| `SiloWatch.Domain.Tests` (110) | Regras das entidades, parâmetros, chaves de gateway, simulador e cenários, configuração dos conectores; **motor de análise** (regressão, RN-01 a RN-05, com o simulador verdadeiro: sem falsos alarmes e ponto quente apanhado antes do limite); **alertas** (ciclo de vida, sem repetição, resolução automática) |
| `SiloWatch.Gateway.Tests` (9) | Sem internet nada se apaga; com internet o buffer esvazia por ordem; ligação que cai a meio; resposta perdida reenviada sem duplicar; arranque sem internet com a configuração guardada |
| `SiloWatch.Api.Tests` (21) | 401 sem chave ou com chave errada; reenvio não duplica; sensor de outra unidade rejeitado; chave regenerada revoga a antiga; gateway desactivado recusado; painel mostra online e pendentes; CSV com endereços OPC UA; erros em português; **ponto quente → alerta → notificação → Crítico sem duplicar; ciclo de vida pela API; lote recebido dispara a análise** |

O GitHub Actions ([.github/workflows/ci.yml](.github/workflows/ci.yml)) corre todos os testes em cada `push`.

---

## 8. Segurança

- **Chaves dos gateways (RNF-05).** São geradas aleatoriamente (256 bits) e mostradas uma única vez.
  A base de dados guarda só o hash SHA-256. Podem ser regeneradas (a antiga deixa de funcionar) e o
  gateway pode ser desactivado.
- **Isolamento por unidade.** Um gateway só consegue gravar leituras de sensores da sua própria unidade.
- **Segredos fora do código.** Palavras-passe e chaves de produção vêm do `.env` ou de variáveis de
  ambiente. As chaves em `appsettings.Development.json` servem **só** para desenvolvimento local.
- **OPC UA.** Em produção use `usarSeguranca: true` (ligação cifrada e assinada), confie no certificado
  do servidor (`aceitarCertificadosNaoConfiaveis: false`) e um utilizador OPC UA só com permissões de
  leitura.
- **Base de dados.** A porta 1433 só fica acessível em `127.0.0.1`. Nunca a abra para a internet.
- **Ainda em falta:** a autenticação de utilizadores (ASP.NET Core Identity) chega na semana 4. Até lá,
  os endpoints de gestão estão abertos e o SiloWatch só deve correr em ambiente de desenvolvimento.

---

## 9. Requisitos cobertos

| Semana | Requisitos | Documento |
| --- | --- | --- |
| 1. Fundações | RF-01 a RF-05, RF-07, RNF-01, RNF-17 | [SEMANA-1.md](SEMANA-1.md) |
| 2. Dados a fluir | RF-06, RF-08, RF-09, RF-11, RNF-02, RNF-05, RNF-06, RNF-07, HU-09, HU-10 | [SEMANA-2.md](SEMANA-2.md) |
| 3. Motor de análise | RF-14 a RF-21 (RF-20 incluído), RN-01 a RN-05, RN-09, RN-10, HU-02, HU-11 | [SEMANA-3.md](SEMANA-3.md) |
| 4. Ver | RF-28 a RF-30, RF-34, RF-35 | — |
| 5. Decidir | RF-12, RF-13, RF-23, RF-24, RF-26, RF-27 | — |
| 6. Apresentar | Should, README final, vídeo | — |

---

## 10. Decisões de arquitectura (ADR)

| ADR | Decisão |
| --- | --- |
| [0001](docs/adr/0001-camadas-e-dominio-sem-dependencias.md) | Camadas e domínio sem dependências |
| [0002](docs/adr/0002-identificadores-guid-gerados-no-dominio.md) | Identificadores Guid gerados no domínio |
| [0003](docs/adr/0003-projecto-contracts-entre-gateway-e-api.md) | Projecto Contracts entre o gateway e a API |
| [0004](docs/adr/0004-autenticacao-dos-gateways-por-chave.md) | Autenticação dos gateways por chave com hash SHA-256 |
| [0005](docs/adr/0005-idempotencia-pela-chave-primaria.md) | Idempotência pela chave primária (SensorId, DataHora) |
| [0006](docs/adr/0006-buffer-sqlite-store-and-forward.md) | Buffer SQLite e store and forward no gateway |
| [0007](docs/adr/0007-opc-ua-biblioteca-1-5.md) | OPC UA com a biblioteca oficial, linha 1.5 |
| [0008](docs/adr/0008-motor-de-analise-dentro-da-api.md) | Motor de análise: regras no domínio, execução dentro da API |
| [0009](docs/adr/0009-notificacoes-por-canais.md) | Notificações por canais trocáveis; email com SmtpClient e Mailpit |

---

## 11. Problemas comuns

| Sintoma | Causa e solução |
| --- | --- |
| `open //./pipe/dockerDesktopLinuxEngine` | O Docker Desktop não está a correr. Abra-o e espere por "Engine running". |
| `dotnet-ef` não encontrado | Instale-o (secção 4) e reabra o terminal. |
| `You must install .NET to run this application` ao usar `dotnet ef` | O .NET está instalado na pasta do utilizador. Defina `DOTNET_ROOT` (`C:\Users\<utilizador>\AppData\Local\Microsoft\dotnet`) e reinicie o VS Code inteiro. |
| Timeout ao ligar ao SQL Server com `localhost` | `localhost` resolve primeiro para IPv6 (`::1`), mas o Docker só publica a porta em IPv4. Use `127.0.0.1`. |
| Gateway: "A API recusou a chave deste gateway (401)" | `Gateway:ChaveApi` diferente da chave da API, ou gateway desactivado. |
| Gateway: "respondeu 404" | `Gateway:UrlServidor` errado, ou a API em execução é anterior à semana 2. |
| Gateway: "Sem configuração" | A API não responde e o gateway nunca a contactou. Arranque primeiro a API. |
| `dotnet build` falha com "file is locked by SiloWatch.Api" | A API está a correr. Pare-a (Ctrl+C) ou compile com `-c Release`. |
| Testes da API falham a arrancar | O Docker não está a correr (o Testcontainers precisa dele). |
| Conector OPC UA "sem ligação" | O servidor não está a correr (`docker compose --profile opcua up -d opcua`) ou o `url` está errado. |
