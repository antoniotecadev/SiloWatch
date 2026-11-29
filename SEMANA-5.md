# Semana 5 — Decidir

Objectivo da semana: passar de "o que se passa" para "o que fazer". Quando arejar, quanto grão e quanto
dinheiro está em risco, e que silo escoar primeiro, sempre com a explicação em português simples.

**Marco atingido:** com um ponto quente no silo S3, o painel mostra **17 t e 4 738 625 Kz em risco**, o email
do alerta diz o mesmo, a ordem de escoamento põe o **S3 em primeiro** ("ponto quente no cabo 2 a subir
0,9 °C/dia, crítico previsto em 3,5 dias") e a página Decidir diz **quando arejar**, com a energia em kWh,
a partir da meteorologia de Benguela (real ou de demonstração).

---

## O que já está feito

| Requisito | Onde está |
| --- | --- |
| RF-12 Entrada de lotes (data, toneladas, humidade, impurezas, origem, preço) | `Domain/Entidades/Lote.cs`, `Silo.RegistarEntrada`; `POST /api/silos/{id}/lotes` |
| RF-13 Saídas parciais e totais | `Silo.RegistarSaida` (FIFO, lote mais antigo primeiro); `POST /api/silos/{id}/saidas` |
| HU-07 Não passar da capacidade livre; stock e risco actualizam-se | Validado no `Silo`; depois de cada entrada ou saída, o silo é reanalisado |
| RF-23 Meteorologia actual e prevista (48 h) | `Application/Meteorologia/`, `Infrastructure/Meteorologia/OpenMeteoFornecedor.cs`; tabela `LeiturasExteriores` |
| RF-24 Janelas de arejamento com horas e kWh (RN-06) | `Domain/Decisao/Arejamento.cs`; `GET /api/unidades/{id}/arejamento` |
| RF-25 Registar se a recomendação foi aceite e executada (Should) | `Domain/Entidades/DecisaoArejamento.cs`; `POST /api/silos/{id}/arejamento/decisoes` |
| RF-26 Toneladas e Kz em risco por silo e unidade (RN-07) | `Domain/Decisao/Risco.cs`; calculado em cada análise (`AnaliseSilo`) e somado no painel |
| RF-27 Ordem de escoamento com justificação (RN-08) | `Domain/Decisao/OrdemEscoamento.cs`; `GET /api/escoamento` |
| HU-04 Saber quando arejar | Página **Decidir → Arejamento** e cartão no silo; sem janela, explica porquê |
| HU-05 Decidir o que escoar primeiro | Página **Decidir → Ordem de escoamento** |
| RNF-13 Kz com separadores angolanos | `Formato.Kwanzas` (API) e `kwanzas()` (frontend): "4 738 625 Kz" |

**Testes:** 186 no total (138 do domínio, 9 do gateway e 39 de integração).

---

## As regras desta semana (secção 5 dos requisitos)

**RN-06 Arejamento.** Para cada hora das próximas 48 h, a hora é favorável se o ar está pelo menos
**5 °C mais frio** do que a temperatura média do grão, com **75% de humidade ou menos** e **sem chuva**
prevista (≥ 0,1 mm ou probabilidade ≥ 50%). Horas favoráveis seguidas formam uma janela, e só contam janelas
de **2 h ou mais**. A recomendada é a primeira. Energia = potência dos ventiladores × horas. Sem janela, o
sistema diz porquê: quantas horas têm ar quente, húmido ou chuva.

**RN-07 Risco.** Toneladas em risco = stock × (sensores em Atenção ou Crítico ÷ sensores válidos).
Valor = toneladas × preço médio por tonelada dos lotes activos (pesado pelas toneladas). É uma
**estimativa**, e o ecrã diz isso.

**RN-08 Escoamento.** Silos com stock, por: índice de risco (maior primeiro) → dias até ao crítico (menor
primeiro) → humidade à entrada (maior primeiro) → data de entrada (mais antigo primeiro). A justificação usa
o critério que decidiu cada posição. Previsões a mais de 30 dias não contam: num silo saudável, "36 dias"
é ruído da regressão, não uma previsão.

---

## A meteorologia: real e de demonstração

- **Real (por omissão):** Open-Meteo, gratuito e sem chave. Fica guardada na base de dados; se o serviço
  falhar, usa-se a última previsão guardada (ou a de demonstração, se não houver nenhuma), e o ecrã diz qual.
- **Demonstração:** noites frescas e secas e uma tarde de chuva no segundo dia, para mostrar uma janela
  recomendada. O Técnico ou o Administrador alternam no ecrã (botão "Usar previsão de demonstração").

> Em Novembro, a meteorologia real de Benguela anda nos 24–26 °C com 75–87% de humidade: mais quente e mais
> húmida do que o grão. A resposta correcta é **"não arejar"**, com a explicação. É isso que a HU-04 pede
> quando não há horas favoráveis. A previsão de demonstração mostra o outro caso.

Ver [ADR 0012](docs/adr/0012-meteorologia-open-meteo-com-cache-e-demonstracao.md).

---

## Dados de demonstração (valores ilustrativos)

| Silo | Stock | Humidade à entrada | Preço médio | Lote mais antigo |
| --- | --- | --- | --- | --- |
| S1 | 650 t (2 lotes) | 13,2% | ~275 800 Kz/t | há 45 dias |
| S2 | 600 t | **14,8%** (o mais húmido) | 275 000 Kz/t | há 30 dias |
| S3 | **800 t** (o do guião) | 13,4% | ~283 750 Kz/t | há 40 dias |
| S4 | 450 t | 12,8% | 260 000 Kz/t | **há 75 dias** |
| L1, L2 (trigo) | 1 100 t e 700 t | 12,5% e 13% | ~410 000–425 000 Kz/t | — |

---

## Lê o código por esta ordem

1. `Domain/Entidades/Lote.cs` e os métodos novos do `Silo.cs` (RegistarEntrada, RegistarSaida).
2. `Domain/Decisao/Risco.cs`: duas funções curtas.
3. `Domain/Decisao/Arejamento.cs`: as horas favoráveis, as janelas e a explicação.
4. `Domain/Decisao/OrdemEscoamento.cs`: a ordenação e as justificações.
5. `tests/SiloWatch.Domain.Tests/DecisaoTests.cs`: cada regra com exemplos.
6. `Application/Meteorologia/MeteorologiaService.cs`: cache, reserva e espera depois de uma falha.
7. `Application/Decisao/ArejamentoService.cs` e `EscoamentoService.cs`.
8. `Application/Analise/AnaliseService.cs`: o bloco "RN-07" calcula o risco em cada análise.
9. `web/src/app/(painel)/decidir/` e `web/src/components/arejamento-unidade.tsx`, `escoamento.tsx`, `stock-silo.tsx`.

---

## Passos para testar

Arranque igual ao da semana 4 (`docker compose up --build`, ou `dotnet run` + `npm run dev`). No primeiro
arranque, a API cria os lotes de demonstração.

1. Entra como **gestor@moagem-exemplo.ao**. O painel mostra o stock de cada silo e "0 Kz em risco".
2. **Decidir → Arejamento** (Moagem de Benguela): com a meteorologia real, aparece muito provavelmente
   "Não arejar nas próximas 48 h", com a explicação. O gráfico mostra a temperatura, a humidade e a chuva.
3. Entra como **tecnico@tecnimil-exemplo.ao** e carrega em **"Usar previsão de demonstração"**: cada silo
   passa a ter uma janela ("Arejar hoje das 23h00 às 08h00 · 135 kWh"), marcada a verde no gráfico.
4. Como **operador@moagem-exemplo.ao**: **Aceitar** a janela do S1 e, depois, **Marcar executada**.
   Para **Rejeitar…**, é obrigatório escrever o motivo.
5. Como técnico, no **Silo S3**, **Ponto quente (6 dias)**. O cartão "Stock e valor em risco" mostra
   ~17 t e ~4,7 milhões de Kz; o painel soma-o na unidade; o email no Mailpit traz a linha "Grão em risco".
6. **Decidir → Ordem de escoamento**: S3 em primeiro, com a justificação; os outros desempatados pela
   humidade (o S2, com 14,8%, vem a seguir).
7. Como gestor, no **Silo S4**: **Registar entrada** de 600 t → recusado ("só tem 550 t livres"). Regista
   100 t e depois uma **saída** de 150 t: o stock passa a 400 t e sai primeiro do lote mais antigo.
8. Como técnico: **Repor silo saudável** no S3 e **Usar meteorologia real**.

---

## Se algo correr mal

| Sintoma | Causa provável |
| --- | --- |
| "Fonte: Demonstração (reserva: Open-Meteo indisponível)" | Sem internet na API. Funciona na mesma; volta a tentar o Open-Meteo de 10 em 10 minutos. |
| "Sem temperatura do grão" no arejamento | O silo não tem sensores válidos (sem leituras recentes). Arranca o gateway ou repõe o silo. |
| Valor em risco 0 com um ponto quente | O silo não tem stock (registar uma entrada) ou a análise ainda não correu (aparece em segundos). |
| "Só tem X t livres" ao registar | É a regra HU-07: a entrada não pode passar da capacidade do silo. |

---

## O que ficou de fora

- **Registo de quem mudou parâmetros** (RF-36, Should) e **escalonamento** (RN-11, Should).
- A decisão de arejamento é registada, mas o SiloWatch **nunca liga os ventiladores** (só leitura, RNF-01).

## Próxima semana: apresentar

Os "Should" que couberem (relatório PDF semanal, escalonamento), testes finais, README final, guião da
demonstração e vídeo de 3 minutos.
