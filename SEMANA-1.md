# Semana 1 — Fundações

Objectivo da semana: ter a solução organizada em camadas, os cadastros a funcionar (RF-01 a RF-05),
o simulador com cenários (RF-07), Docker e testes automáticos no GitHub.

## O que já está feito

| Requisito | Onde está |
| --- | --- |
| RF-01 Clientes e unidades | `Domain/Entidades/Cliente.cs`, `Unidade.cs`, endpoints `/api/clientes` |
| RF-02 Silos | `Domain/Entidades/Silo.cs`, endpoint `POST /api/unidades/{id}/silos` |
| RF-03 Gerar cabos e sensores | `Silo.GerarCabosESensores` |
| RF-04 Tipos de grão com parâmetros | `TipoGrao.cs`, `Parametros/ParametrosAnalise.cs` |
| RF-05 Parâmetros por silo | `Silo.DefinirParametro`, `Parametros/CatalogoParametros.cs` |
| RF-07 Simulador com cenários | `Connectors/Simulador/` |
| RNF-01 Só leitura | `IConectorLeitura` não tem métodos de escrita |
| RNF-17 Arranque com um comando | `docker-compose.yml`, `Dockerfile` |

## Lê o código por esta ordem

1. `Domain/Entidades/Silo.cs` — o coração do modelo. Repara que as propriedades têm `private set`:
   ninguém de fora consegue pôr o silo num estado inválido, só os métodos do próprio silo.
2. `Domain/Parametros/ParametrosAnalise.cs` e `CatalogoParametros.cs` — os limites da secção 5
   do documento de requisitos, e como um silo sobrepõe um valor sem estragar o do tipo de grão.
3. `tests/.../SiloTests.cs` e `ParametrosTests.cs` — os testes explicam as regras melhor do que comentários.
4. `Connectors/Simulador/SimuladorConector.cs` — como se finge um silo real.
5. `tests/.../SimuladorTests.cs` — repara no `RelogioFixo`: o teste "viaja" 3 dias sem esperar.
6. `Application/Cadastros/CadastroService.cs` — os casos de uso: validar, chamar o domínio, gravar.
7. `Infrastructure/Persistencia/` — como as classes viram tabelas no SQL Server.
8. `Api/Program.cs` e `Api/Endpoints/` — como tudo é exposto em HTTP.

## Decisões que deves saber explicar na apresentação

**Porquê camadas?** O domínio não sabe que existe SQL Server nem HTTP. Se amanhã a TECNIMIL quiser
outra base de dados ou uma app móvel, as regras não mudam. Também é por isso que os testes do domínio
correm em milissegundos, sem base de dados.

**Porquê os Id são criados no domínio (`Guid.NewGuid`) e não pela base de dados?** Porque o gateway
(semana 2) vai criar dados sem ligação ao servidor. Com Guid, nunca há colisões. Por isso a configuração
EF usa `ValueGeneratedNever()`.

**Porquê `TimeProvider` em vez de `DateTime.Now`?** Para os testes controlarem o relógio. Na semana 3,
o motor de análise vai precisar de testes do tipo "depois de 72 horas a subir 0,8 °C/dia, há alerta".

**Porquê o simulador é determinístico?** Mesma semente, mesmos valores. A demonstração corre sempre
igual e os testes nunca falham por azar. O ruído vem de uma função de hash (FNV-1a), não de `Random`.

**Porquê os parâmetros do tipo de grão numa coluna JSON?** São 16 valores que mudam juntos e vão
crescer. Uma coluna JSON evita 16 colunas e migrações sempre que se acrescenta um parâmetro.

**Porquê `IConectorLeitura` não tem escrita?** É a garantia, no próprio código, de que o SiloWatch
nunca comanda equipamentos da fábrica (RNF-01). Um engenheiro de automação vai valorizar isto.

## Passos para pôr a funcionar

1. Instala o .NET SDK 10, o Docker e o `dotnet-ef` (ver README).
2. `dotnet build` na raiz. Os pacotes NuGet usam versões flutuantes (`10.*`), por isso trazem a versão
   estável mais recente. Depois de compilar, corre `dotnet list package` e fixa as versões que te
   aparecerem nos `.csproj` (é boa prática em projectos reais).
3. `dotnet test` — devem passar 29 testes.
4. Sobe a base de dados, cria a migração `Inicial` e arranca a API (README, secção "Arrancar").
5. Em <http://localhost:5080/scalar> experimenta, por esta ordem:
   - `GET /api/clientes` → copia o `id` do cliente de demonstração;
   - `GET /api/clientes/{id}/unidades` → copia o `id` da Moagem de Benguela;
   - `GET /api/unidades/{id}/silos` → copia o `id` do silo S1;
   - `GET /api/silos/{id}` → vês os 6 cabos e 48 sensores;
   - `GET /api/silos/{id}/simulacao/serie?endereco=S1.C2.N4&horas=72&cenario=PontoQuente`
     → as primeiras 24 h ficam estáveis e depois a temperatura sobe;
   - `PUT /api/silos/{id}/parametros/TemperaturaCritica` com `{ "valor": 20 }` → resposta 400
     em português, porque fica abaixo do limite de atenção.
6. `docker compose up --build` para confirmar que tudo corre em contentores.
7. Cria o repositório no GitHub, faz `push` e confirma que o separador **Actions** fica verde.

## Se algo correr mal

| Sintoma | Causa provável |
| --- | --- |
| `NETSDK1045` ou erro sobre `net10.0` | Tens um SDK mais antigo. Instala o .NET 10 ou muda `TargetFramework` em `Directory.Build.props` (e no Dockerfile) |
| Não abre o ficheiro `SiloWatch.slnx` | Visual Studio antigo. Actualiza, ou usa `dotnet build` na linha de comandos |
| Aviso "Ainda não existem migrações" | Falta o passo 2 do README |
| `Login failed for user 'sa'` | A palavra-passe do `.env` é diferente da do `appsettings.json` |
| Erro de compilação no `Scalar` | Mudou a API do pacote. Fixa uma versão anterior ou troca por `Swashbuckle.AspNetCore` |
| `AsSplitQuery` não existe (erro CS1061) | Já corrigido: o método vem do pacote Relational, que a Application não usa |
| Timeout ao ligar ao SQL Server | `localhost` resolve para IPv6 (`::1`) e o Docker só publica em IPv4. Usa `127.0.0.1` |
| `dotnet ef`: "You must install .NET" | Define `DOTNET_ROOT` e reinicia o VS Code (ver README, secção 11) |

Nota: a solução completa compila e todos os testes passam com o .NET 10 (verificado na semana 2).

## Exercícios para fazeres sozinho (consolidam a semana)

1. Acrescenta `PUT /api/clientes/{id}` para mudar o nome do cliente (o método `DefinirNome` já existe).
2. Escreve um teste que garanta que um silo com 1 cabo tem esse cabo na posição (0, 0) e que os
   sensores ficam com endereços `S1.C1.N1`, `S1.C1.N2`, ...
3. Acrescenta ao simulador um cenário `CenarioArrefecimento` (o grão arrefece depois de um arejamento).
   Começa pelo teste.

## Próxima semana: dados a fluir

O gateway (Worker Service com SQLite) vai ler o simulador de 10 em 10 minutos, guardar localmente
e enviar para a API, sem perder nada quando a internet falha. Depois, o primeiro conector real: OPC UA.
