# Semana 3 — Motor de análise

Objectivo da semana: transformar as leituras em decisões. Cada sensor é classificado (Normal, Atenção,
Crítico ou Avariado), cada silo recebe um índice de risco de 0 a 100, e os problemas viram alertas com
ciclo de vida e email.

**Marco atingido:** uma leitura simulada vira alerta no email. Com o cenário "ponto quente" no silo S3,
o motor detecta a subida de 0,8 °C/dia **antes** do limite crítico, cria um alerta de Atenção com
"crítico previsto em ~4 dias" e envia o email ao gestor e ao operador. Se a subida continuar, o mesmo
alerta passa a Crítico (não se cria outro) e volta a notificar, agora também por SMS e WhatsApp (simulados).

---

## O que já está feito

| Requisito | Onde está |
| --- | --- |
| RF-14 Analisar a cada lote e de hora a hora | `Application/Analise/FilaAnalise.cs`, `Api/Analise/MotorAnaliseWorker.cs`, `IngestaoService` (passo 5) |
| RF-15 Temperatura, velocidade (°C/dia) e dias até ao crítico | `Domain/Analise/Regressao.cs`, `MotorAnalise.cs` |
| RF-16 Índice de risco 0–100 (RN-05) | `MotorAnalise.IndiceRisco`, `EstadoDoIndice` |
| RF-17 Sensores avariados fora dos cálculos (RN-04) | `MotorAnalise.AvaliarSensor` |
| RF-18 Alertas com severidade, local, valores e explicação | `Domain/Entidades/Alerta.cs` |
| RF-19 Ciclo de vida, com quem e quando (RN-09) | `Alerta.Reconhecer/IniciarTratamento/Resolver`; `POST /api/alertas/{id}/...` |
| RF-20 Acção tomada (Should) | `Alerta.Accao` + `AccaoDescricao`, obrigatória para resolver |
| RF-21 Email conforme severidade e perfil; SMS e WhatsApp simulados | `Application/Notificacoes/`, `Infrastructure/Notificacoes/Canais.cs` |
| RN-10 Sem repetição | `Domain/Analise/GestorAlertas.cs` + índice único filtrado na tabela `Alertas` |
| HU-02 Avisado antes do problema | Teste `RN02_HU02_...` e teste de integração `Marco_da_semana_...` |
| HU-11 Sensor avariado gera alerta técnico | Alertas `Tecnico` vão só para o perfil Técnico |

**Testes:** 140 no total (110 do domínio, 9 do gateway e 21 de integração da API com SQL Server real).

---

## Como o motor decide (secção 5 dos requisitos)

Para cada sensor, por esta ordem:

1. **RN-04 — Posso confiar neste sensor?** Fica *Avariado* se não envia leituras há mais de 3 intervalos
   (30 min) enquanto os outros enviam, se o valor está fora da faixa física (-10 a 70 °C), se saltou mais
   de 8 °C de uma leitura para a outra, ou se está parado (variação < 0,05 °C) há 48 h. Um sensor avariado
   não entra em mais nenhuma conta e gera um alerta **técnico** (para a TECNIMIL, não para o operador).
2. **RN-01 — Limite absoluto.** ≥ 28 °C Atenção; ≥ 32 °C Crítico.
3. **RN-02 — Velocidade de subida.** É a inclinação da recta de regressão linear das leituras das últimas
   72 h, em °C/dia. ≥ 0,5 Atenção; ≥ 1,0 Crítico; e também Crítico se, ao ritmo actual, o crítico chega em
   3 dias ou menos. Só se calcula com pelo menos 75% da janela coberta (54 h): com menos, o ciclo dia/noite
   do topo do silo parecia uma subida.
4. **RN-03 — Vizinhos.** Atenção se estiver 4 °C ou mais acima da média dos vizinhos válidos (mesmo cabo um
   nível acima e abaixo; cabos ao lado no mesmo nível, em anel).
5. O estado final é o **pior** de RN-01 a RN-03.

Para o silo: **RN-05** `IR = 0,6 × pior pontuação + 0,4 × 100 × (sensores com problema ÷ válidos)`, com
Normal 0, Atenção 50, Crítico 100. IR < 30 Normal; 30–59 Atenção; ≥ 60 Crítico. Um só sensor em Atenção
num silo de 48 dá IR 31: o silo muda de cor.

Todos os limites vêm dos parâmetros do tipo de grão, com as sobreposições do silo (RF-04, RF-05).

---

## Lê o código por esta ordem

1. `Domain/Analise/Regressao.cs` — 30 linhas: a fórmula da velocidade.
2. `Domain/Analise/MotorAnalise.cs` — as regras. Começa por `AnalisarSilo` e segue os passos 1, 2 e 3.
3. `tests/SiloWatch.Domain.Tests/MotorAnaliseTests.cs` — repara nos testes que usam o **simulador
   verdadeiro**: o silo saudável fica Normal a qualquer hora do dia (sem falsos alarmes) e o ponto quente
   é apanhado antes dos 28 °C.
4. `Domain/Entidades/Alerta.cs` e `Domain/Analise/GestorAlertas.cs` — ciclo de vida e "sem repetição".
5. `Application/Analise/AnaliseService.cs` — ir buscar as leituras, chamar o motor, gravar, notificar.
6. `Api/Analise/MotorAnaliseWorker.cs` e `Application/Analise/FilaAnalise.cs` — quando é que o motor corre.
7. `Application/Notificacoes/NotificacaoService.cs` — quem recebe o quê; o texto dos emails.
8. `Application/Demonstracao/DemonstracaoService.cs` — como a demonstração "viaja no tempo".
9. `Infrastructure/Persistencia/Configuracoes/AnaliseConfiguracao.cs` e a migração `..._Analise.cs`.

---

## Decisões que deves saber explicar

**Porquê regressão linear e não "última menos primeira"?** Uma leitura com ruído no início ou no fim da
janela mudaria muito o resultado. A recta usa todas as leituras das 72 h, e um pico isolado quase não a
mexe (há um teste que prova isto).

**Porque é que as janelas contam a partir da última leitura do silo, e não de "agora"?** Se a internet do
gateway cair 2 horas, todos os sensores ficariam "sem leituras há 30 min" e haveria 192 alertas de
"sensor avariado" falsos. Assim, o silo aparece como "sem comunicação" (o problema é a ligação, e o
painel técnico do gateway já o mostra) e só é avariado o sensor que se cala enquanto os outros falam.

**Porque é que o motor corre dentro da API e não num programa à parte?** É mais simples de instalar e
de vigiar, e chega para o volume previsto. As regras estão no domínio, por isso mudar o motor de sítio
mais tarde não mexe nelas. Ver [ADR 0008](docs/adr/0008-motor-de-analise-dentro-da-api.md).

**Como é que se garante que um alerta não se repete (RN-10)?** De duas formas: o `GestorAlertas` procura
o alerta aberto do mesmo sensor e regra e actualiza-o; e a base de dados tem um índice único filtrado que
recusa um segundo alerta aberto igual, mesmo que houvesse um erro no código.

**Porque é que a severidade de um alerta aberto nunca desce?** Para não haver alertas a piscar entre
Atenção e Crítico. Quando a situação normaliza durante 24 h, o alerta resolve-se sozinho (RN-09).

**Como é que a demonstração mostra dias de subida em segundos?** O simulador é determinístico: a mesma
configuração no mesmo instante dá sempre o mesmo valor. A demonstração põe o cenário com início no
passado (por exemplo, há 6 dias), gera com essa configuração as leituras que o gateway teria recolhido
nas últimas 96 h e analisa o silo. O gateway recebe a configuração nova e continua a série a partir dali
**exactamente** com os mesmos valores (verificado: 29,16 °C no histórico e no gateway).

---

## Passos para testar (para quem vai experimentar o projecto)

> **Desde a semana 4, a API exige login** e há um dashboard em <http://localhost:3000> com botões para
> estes cenários. O guião actualizado está no [SEMANA-4.md](SEMANA-4.md). Para seguir os passos abaixo no
> Scalar, faz primeiro `POST /api/auth/login` (`admin@silowatch.local` / `SiloWatch!2026`) e cola o token
> em **Authentication**. Para reconhecer e resolver alertas, o corpo já não leva `utilizador`: o nome vem do login.

### Opção A — tudo em contentores (um comando)

```bash
cp .env.example .env              # só na primeira vez
docker compose up --build         # SQL Server + API + gateway + Mailpit
```

Espera pela linha `Now listening on: http://[::]:8080` no log da API (no primeiro arranque demora, porque
cria a base de dados e gera 96 h de histórico de demonstração). Depois:

- API e documentação interactiva: <http://localhost:8080/scalar>
- Caixa de email (todos os emails do SiloWatch): <http://localhost:8025>

### Opção B — desenvolvimento com `dotnet run`

```bash
docker compose up -d sqlserver mailpit
dotnet run --project src/SiloWatch.Api          # http://localhost:5080/scalar
dotnet run --project src/SiloWatch.Gateway      # noutro terminal
```

### O guião (no Scalar, por esta ordem)

1. `GET /api/clientes` → copia o `id`; `GET /api/clientes/{id}/unidades` → copia o `id` da Moagem de Benguela.
2. **O painel:** `GET /api/unidades/{id}/analise` → os 4 silos em `Normal`, índice de risco 0.
3. `GET /api/unidades/{id}/silos` → copia o `id` do **S3**.
4. **O problema nasce:** `POST /api/demo/silos/{idS3}/cenario` com o corpo `{}`.
   A resposta mostra o silo em `Atencao` e dois alertas no sensor `S3.C2.N4`: temperatura acima de 28 °C
   e "a subir 0,79 °C/dia … atinge 32 °C em 3,6 dias".
5. **O email:** abre <http://localhost:8025>. Estão lá os emails para o gestor e para o operador.
6. **Piora:** repete o passo 4 com `{ "diasDesdeInicio": 8 }`. Os mesmos alertas passam a `Critico`
   (repara que o `id` é igual) e chega um email novo "Passou a CRÍTICO". O log da API mostra também o
   SMS e o WhatsApp simulados.
7. **O operador trata do alerta:** `GET /api/alertas` → copia o `id` de um alerta. Depois:
   - `POST /api/alertas/{id}/reconhecer` com `{ "utilizador": "Operador Ana" }`;
   - `POST /api/alertas/{id}/resolver` com `{ "utilizador": "Ana", "accao": "Arejamento", "descricao": "" }`
     → **400**: "Para resolver um alerta é preciso descrever a acção feita";
   - repete com `"descricao": "Arejamento das 02h00 às 06h00."` → `Resolvido`, com quem e quando.
8. **Sensor avariado:** `POST /api/demo/silos/{idS3}/cenario` com
   `{ "tipo": "SensorAvariado", "endereco": "S3.C1.N1", "avaria": "ValoresAbsurdos" }` → alerta técnico,
   e o email vai só para `tecnico@tecnimil-exemplo.ao`.
9. **Repor:** `DELETE /api/demo/silos/{idS3}/cenario` → silo saudável e alertas resolvidos.

Detalhe de qualquer silo, sensor a sensor: `GET /api/silos/{id}/analise`.

---

## Se algo correr mal

| Sintoma | Causa provável |
| --- | --- |
| Os emails não aparecem no Mailpit | O contentor `mailpit` não está a correr (`docker compose up -d mailpit`). Os envios falhados ficam em `GET /api/alertas/{id}` com estado `Falhou`. |
| `POST /api/demo/...` responde 400 "não estão ligados a nenhum conector Simulador" | O silo é do Lobito (não tem gateway) ou os sensores foram mudados para o OPC UA. Usa um silo de Benguela. |
| Todos os silos em `SemDados` | Ainda não há leituras: arranca o gateway, ou confirma `Demo:GerarHistoricoInicial = true`. |
| O silo aparece com `semComunicacao: true` | O gateway não envia leituras há mais de 30 min. Não é avaria dos sensores. |
| O gateway demora a mostrar o cenário | Aplica a configuração nova de 30 em 30 s (desenvolvimento e docker-compose) ou de 5 em 5 min (produção). Os alertas não dependem disso: aparecem logo. |
| `dotnet build` falha com "file is locked" | A API ou o gateway estão a correr. Pára-os. |

---

## O que ficou de fora (e porquê)

- **RN-11 / RF-22 Escalonamento** (Should): um Crítico não reconhecido em 2 h ao Gestor, em 6 h ao Director.
  O Director já está nos destinatários; falta o temporizador.
- **Utilizadores e perfis reais** chegam na semana 4 (ASP.NET Core Identity). Até lá, os destinatários vêm
  do `appsettings.json` e quem reconhece um alerta escreve o nome no pedido.
- **Tempo real no ecrã** (SignalR) chega com o dashboard da semana 4.

## Próxima semana: ver

Dashboard Blazor multi-unidade, mapa de calor do silo (cabos × níveis) com o estado de cada sensor que o
motor já grava, gráfico de cada sensor com limites e previsão, autenticação e perfis.
