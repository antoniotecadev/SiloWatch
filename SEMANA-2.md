# Semana 2 — Dados a fluir

Objectivo da semana: as leituras saem da "fábrica" (simulador ou OPC UA real), passam por um gateway que
aguenta a internet a falhar, e chegam à base de dados central sem perdas nem duplicados.

**Marco atingido:** com a API e o gateway a correr, a cada ronda de recolha 192 leituras de Benguela
chegam ao SQL Server. Cortando a ligação, o gateway guarda tudo e, quando a ligação volta, envia por
ordem: a série de cada sensor fica sem buracos.

---

## O que já está feito

| Requisito | Onde está |
| --- | --- |
| RF-06 Conectores por unidade e mapeamento sensor → endereço | `Domain/Entidades/Gateway.cs`, `Conector.cs`, `MapeamentoTag.cs`; `Application/Gateways/GatewayService.cs`; endpoints em `Api/Endpoints/AquisicaoEndpoints.cs` |
| RF-08 Gateway guarda sem ligação e reenvia por ordem | `Gateway/Armazenamento/BufferLeituras.cs`, `Gateway/Trabalho/ServicoEnvio.cs`, `EnvioWorker.cs` |
| RF-09 API recebe lotes, valida e rejeita duplicados | `Application/Ingestao/IngestaoService.cs`, `Api/Endpoints/GatewayEndpoints.cs` |
| RF-11 Estado de cada gateway | `Gateway.EstadoEm`, `GET /api/unidades/{id}/gateways` |
| RNF-01 Só leitura | `IConectorLeitura` sem escrita; `OpcUaConector` só usa o serviço Read |
| RNF-02 Só ligações de saída | O gateway é sempre o cliente; a API nunca o chama |
| RNF-05 Chave por gateway, revogável | `Domain/Comum/ChaveApi.cs`, `Api/Autenticacao/AutenticacaoGatewayHandler.cs` |
| RNF-06 Pelo menos 7 dias sem ligação | `Gateway:RetencaoDias` (30 por omissão, mínimo 7) |
| RNF-07 Envio idempotente | Chave primária `(SensorId, DataHora)` + verificação no `IngestaoService` |
| HU-09 Testar a ligação, importar mapeamento CSV | Comando `testar` do gateway; `POST /api/conectores/{id}/mapeamentos/csv` |
| HU-10 Sem ligação 2 h, nada se perde | Testes em `tests/SiloWatch.Gateway.Tests`; passo 4 da demonstração abaixo |
| Conector OPC UA testado com servidor de simulação | `Connectors/OpcUa/OpcUaConector.cs` + OPC PLC no `docker-compose.yml` |

**Testes:** 79 no total (53 do domínio, 9 do gateway e 17 de integração da API com SQL Server real).

---

## Os conceitos novos desta semana, comparados com o que já conheces

| .NET | O que é | Em Node / NestJS |
| --- | --- | --- |
| **Worker Service** (`BackgroundService`) | Programa sem HTTP que corre tarefas em ciclo | Uma app `NestFactory.createApplicationContext` com `@nestjs/schedule` |
| `PeriodicTimer` | Temporizador que espera pelo fim de cada ronda antes de contar a próxima | `setInterval`, mas sem rondas sobrepostas |
| `IHostedService` / `AddHostedService` | Regista uma tarefa de fundo que arranca e pára com a aplicação | `OnApplicationBootstrap` / `OnModuleDestroy` |
| `IOptions<T>` / `IOptionsMonitor<T>` | Configuração tipada; o Monitor vê mudanças ao appsettings sem reiniciar | `ConfigService.get()` com schema |
| `[Required]`, `[Range]` + `ValidateOnStart` | Validação da configuração no arranque | Joi/zod no `ConfigModule` |
| `IHttpClientFactory` | Fábrica de clientes HTTP que renova as ligações | `HttpModule` do Nest (axios) |
| **AuthenticationHandler** | Lê credenciais do pedido e cria o "utilizador" | Uma *Passport strategy* |
| `RequireAuthorization("Gateway")` | Exige um utilizador autenticado por esse esquema | `@UseGuards(AuthGuard('api-key'))` |
| `IDbContextFactory<T>` | Cria DbContexts curtos dentro de singletons | Criar um `PrismaClient`/transacção por operação |
| `ExecuteDeleteAsync` | `DELETE ... WHERE` directo, sem carregar entidades | `prisma.x.deleteMany({ where })` |
| `CreateExecutionStrategy` + transacção | Repete a transacção inteira se a ligação falhar | `prisma.$transaction` com retry |
| **Testcontainers** | Arranca um SQL Server real em Docker para os testes | `testcontainers` para Node, igual |
| `WebApplicationFactory<Program>` | Arranca a API em memória para testes HTTP | `Test.createTestingModule` + `supertest` |

---

## Lê o código por esta ordem

1. **O contrato** — `src/SiloWatch.Contracts/`. São três ficheiros pequenos que mostram o que viaja
   entre o gateway e a API. Se perceberes estes objectos, percebes a semana.
2. **As entidades novas** — `Domain/Entidades/Gateway.cs`, `Conector.cs`, `MapeamentoTag.cs`,
   `Leitura.cs` e `Domain/Comum/ChaveApi.cs`. Repara no `Leitura.NormalizarDataHora`: sem ele, a
   detecção de duplicados falhava por causa dos milissegundos.
3. **A ingestão** — `Application/Ingestao/IngestaoService.cs`. Os 4 passos estão comentados: sensores
   autorizados → validar → saltar os que já existem → gravar.
4. **A autenticação** — `Api/Autenticacao/AutenticacaoGatewayHandler.cs` e `Program.cs`. O Id do
   gateway vem da chave, nunca do corpo do pedido.
5. **O gateway, de fora para dentro** — `Gateway/Program.cs` → `Trabalho/RecolhaWorker.cs` →
   `ServicoRecolha.cs` → `Armazenamento/BufferLeituras.cs` → `Trabalho/EnvioWorker.cs` →
   `ServicoEnvio.cs` → `Servidor/ClienteServidor.cs`.
6. **Os testes do gateway** — `tests/SiloWatch.Gateway.Tests/StoreAndForwardTests.cs`. O
   `ServidorFalso` simula "sem internet" e "a resposta perdeu-se". Estes testes são a prova do RF-08.
7. **O conector OPC UA** — `Connectors/OpcUa/OpcUaConector.cs`. Uma só chamada `Read` para todos os
   sensores, e uma sessão reaproveitada entre rondas.
8. **A gestão** — `Application/Gateways/GatewayService.cs`, sobretudo `AplicarAsync` (a transacção
   que move um sensor de um conector para outro).
9. **As tabelas** — `Infrastructure/Persistencia/Configuracoes/AquisicaoConfiguracao.cs` e a migração
   `..._Aquisicao.cs`. Compara cada `HasKey`/`HasIndex`/`HasPrecision` com o SQL gerado.

---

## Decisões que deves saber explicar na apresentação

**Porque é que o gateway tem um buffer em disco e não só em memória?** Se faltar a luz ou o gateway
reiniciar, uma fila em memória perde-se. O SQLite é um ficheiro: sobrevive a reinícios. As leituras só
saem do buffer depois de a API responder "recebi".

**Como é que se garante que nada se duplica?** O gateway pode enviar o mesmo lote duas vezes (por
exemplo, a API gravou mas a resposta perdeu-se na rede). A tabela `Leituras` tem a chave primária
`(SensorId, DataHora)`: o mesmo sensor não pode ter duas leituras no mesmo segundo. A API verifica
antes de gravar e responde "Duplicadas: N". Isto chama-se **idempotência**: repetir a operação dá o
mesmo resultado que fazê-la uma vez.

**Porque é que a API nunca se liga ao gateway?** Porque a rede da fábrica (OT) não deve aceitar
ligações de fora (RNF-02). O gateway é que pergunta "há configuração nova?" de 5 em 5 minutos. É também
por isso que o teste de ligação (HU-09) é um comando do gateway e não um botão na API.

**Porque guardar só o hash da chave?** Se alguém roubar uma cópia da base de dados, não fica com as
chaves. É o mesmo princípio das palavras-passe. Usamos SHA-256 (rápido) e não bcrypt (lento) porque a
chave tem 256 bits aleatórios: não há dicionário nem força bruta possível.

**Porque é que o OPC UA usa a hora da recolha e não a do servidor?** Muitos servidores só mudam o
`SourceTimestamp` quando o valor muda. Um silo com a temperatura estável pareceria ter sempre a mesma
leitura (e a API descartá-la-ia como duplicada). Para amostragem periódica, conta a hora a que o
gateway leu.

**Porque é que o simulador passou a saber o silo de cada sensor?** Na semana 1 o simulador fingia um
silo de cada vez. O gateway usa um simulador para os 4 silos de Benguela, e "S1.C1.N2" e "S2.C1.N2"
têm o mesmo cabo e nível. Sem o silo, um ponto quente no S1 aqueceria o S2.

**Porque um projecto `Contracts`?** O gateway e a API têm de concordar no formato do JSON. Com as
mesmas classes dos dois lados, um campo mudado parte a compilação em vez de falhar em produção. Ver
[ADR 0003](docs/adr/0003-projecto-contracts-entre-gateway-e-api.md).

**Porque OPC UA 1.5 e não 2.0?** A 2.0 saiu há pouco tempo e mudou muito a API. Quase toda a
documentação e exemplos são da 1.5, que é estável. Ver [ADR 0007](docs/adr/0007-opc-ua-biblioteca-1-5.md).

---

## Passos para pôr a funcionar

Antes de começar: **pára a API que tens a correr** (Ctrl+C), porque ela ainda tem o código da semana 1.

1. Compila e corre os testes (com o Docker a correr):
   ```bash
   dotnet build
   dotnet test          # 79 testes; a primeira vez demora por causa do contentor do SQL Server
   ```
2. Arranca a API. No arranque ela aplica a migração `Aquisicao` e cria o "Gateway Benguela":
   ```bash
   dotnet run --project src/SiloWatch.Api
   ```
3. Noutro terminal, testa e arranca o gateway:
   ```bash
   dotnet run --project src/SiloWatch.Gateway -- testar   # mostra um valor lido de cada conector
   dotnet run --project src/SiloWatch.Gateway             # recolhe de 60 em 60 s (em desenvolvimento)
   ```
   Deves ver no log "Configuração aplicada: Gateway Benguela ... 192 sensores", e depois
   "Ronda de recolha: 192 leituras novas" e "Lote enviado: 192 gravadas".
4. **Demonstração da resiliência (HU-10).** Com o gateway a correr, abre
   `src/SiloWatch.Gateway/appsettings.json` e muda `"SimularSemLigacao": false` para `true`. Grava.
   - O log passa a dizer "Envio adiado ... Ficam N leituras no buffer", com esperas de 5 s, 10 s, 20 s...
   - Ao fim de 3 minutos, `GET /api/unidades/{id}/gateways` mostra `"estado": "SemLigacao"`.
   - Volta a pôr `false`. O gateway envia tudo por ordem ("Lote enviado ... faltam 0").
   - `GET /api/sensores/{id}/leituras` mostra `maiorIntervaloSemLeituras` igual ao intervalo de recolha:
     **não há buracos**.
5. No Scalar (<http://localhost:5080/scalar>) experimenta:
   - `GET /api/unidades/{id}/gateways` → estado, último contacto e leituras pendentes;
   - `GET /api/silos/{id}/leituras/actuais` → último valor de cada um dos 48 sensores;
   - `PUT /api/conectores/{idSimulador}/configuracao` com um cenário `PontoQuente` (exemplo no
     `SiloWatch.Api.http`). Em menos de 30 s o gateway aplica-o sozinho.

### Experimentar o conector OPC UA real

1. Arranca o servidor de simulação: `docker compose --profile opcua up -d opcua`
2. Vai buscar o Id do conector "OPC UA (simulação)": `GET /api/gateways/{idGateway}`
3. Muda os 48 sensores do S4 do simulador para o OPC UA:
   ```http
   POST /api/conectores/{idOpcUa}/mapeamentos/automatico
   { "silo": "S4", "modelo": "nsu=http://microsoft.com/Opc/OpcPlc/;s={endereco}" }
   ```
   A resposta diz `"movidos": 48`: os sensores saíram do conector do simulador.
4. Activa-o: `POST /api/conectores/{idOpcUa}/activar`
5. `dotnet run --project src/SiloWatch.Gateway -- testar` deve mostrar
   `OPC UA (simulação) [OpcUa], 48 sensores: OK, ...S4.C1.N1 = 23,58`.
6. Com o gateway a correr, os valores do S4 em `GET /api/silos/{idS4}/leituras/actuais` são os do
   ficheiro [docker/opcua/silo-s4.json](docker/opcua/silo-s4.json) (23,58; 23,69...).
7. Para voltar atrás: `mapeamentos/automatico` no conector do **Simulador** com `{ "silo": "S4" }` e
   `POST /api/conectores/{idOpcUa}/desactivar`.

> Os valores do OPC PLC são fixos. Provam que o protocolo funciona de ponta a ponta, mas a partir da
> semana 3 o motor de análise vai marcar esses sensores como "parados" (RN-04) ao fim de 48 h. Para a
> demonstração, o simulador continua a ser a fonte principal.

---

## Se algo correr mal

| Sintoma | Causa provável |
| --- | --- |
| `dotnet build` falha com "being used by another process" | A API ou o gateway estão a correr. Pára-os, ou usa `dotnet build -c Release`. |
| Gateway: "respondeu 404" | Estás a falar com uma API antiga (semana 1) ou o `UrlServidor` está errado. |
| Gateway: "recusou a chave (401)" | `Gateway:ChaveApi` ≠ `Demo:ChaveGateway`, ou o gateway foi desactivado/a chave regenerada. |
| Gateway arranca e pára com "ChaveApi em falta" | Falta `DOTNET_ENVIRONMENT=Development` (o `launchSettings.json` trata disso com `dotnet run`). |
| `docker compose up` e o contentor do gateway reinicia sempre | Falta `SILOWATCH_CHAVE_GATEWAY` no `.env` (ver `.env.example`). |
| Testes da API: "Docker is either not running" | Abre o Docker Desktop. |
| O gateway não vê um conector novo | O conector está inactivo, ou ainda não passou o `IntervaloConfiguracaoSegundos`. |

---

## Exercícios para fazeres sozinho

1. **Gateway do Lobito.** Cria um gateway para o Armazém do Lobito (`POST /api/unidades/{id}/gateways`),
   um conector Simulador, mapeia os sensores com `mapeamentos/automatico` (modelo `{endereco}`) e
   activa-o. Arranca um segundo gateway com outra `PastaDados` e a chave nova:
   ```bash
   dotnet run --project src/SiloWatch.Gateway -- --Gateway:ChaveApi=<chave> --Gateway:PastaDados=dados-lobito
   ```
2. **Teste novo.** Em `IngestaoTests`, escreve um teste que prove que uma leitura com qualidade `Ma`
   é gravada com essa qualidade (o motor da semana 3 vai precisar de a excluir).
3. **Melhoria.** Hoje o `GET /api/sensores/{id}/leituras` aceita até 31 dias. Acrescenta um parâmetro
   `limite` (máximo de pontos devolvidos) e escreve o teste primeiro.
4. **Para pensar:** o que acontece se o relógio do gateway estiver 10 minutos adiantado? Encontra no
   código onde isso é tratado e explica porque é que 5 minutos de tolerância é razoável.

---

## Próxima semana: motor de análise

As leituras já estão na base de dados. Na semana 3 transformamo-las em decisões: velocidade de subida
por regressão linear (RN-02), comparação com vizinhos (RN-03), sensor avariado (RN-04), índice de
risco do silo (RN-05) e alertas com ciclo de vida e email (RF-18, RF-19, RF-21). Também vamos acelerar
o tempo do simulador para a demonstração mostrar um ponto quente a nascer em minutos.
