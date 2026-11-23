# ADR 0006 — Buffer SQLite e store and forward no gateway

- **Estado:** aceite (semana 2)
- **Requisitos:** RF-08, RNF-02, RNF-06

## Contexto

Muitos silos estão em zonas com internet instável e falhas de energia. O gateway tem de aguentar pelo
menos 7 dias sem ligação, sem perder leituras, e reenviá-las por ordem.

## Decisão

- **Recolha e envio separados**, em dois `BackgroundService`: o `RecolhaWorker` lê os conectores e
  grava no buffer; o `EnvioWorker` esvazia o buffer para a API. Se a internet cair, só o envio espera.
- **Buffer em SQLite** (um ficheiro), com EF Core, em modo WAL. Sem migrações: o esquema é uma tabela e
  é criado com `EnsureCreated`.
- As leituras **só saem do buffer depois de a API confirmar** a recepção (HTTP 200).
- Envio por ordem cronológica, em lotes de 500, com *exponential backoff* (5 s → 5 min) quando falha.
- Datas no buffer em milissegundos Unix (`long`), porque o SQLite não tem um tipo de data e o EF Core
  não ordena `DateTimeOffset` em SQLite.
- O gateway guarda também a última configuração recebida (`configuracao.json`), para arrancar e
  recolher mesmo sem internet.
- Leituras mais antigas do que `RetencaoDias` (30 por omissão, mínimo 7) são descartadas para o disco
  não encher.

## Consequências

- Um corte de energia perde no máximo a ronda em curso.
- Com 200 sensores de 10 em 10 minutos, 30 dias são cerca de 860 000 linhas, uns 60 MB em disco.
- Lotes rejeitados pela API por serem inválidos (por exemplo, um sensor apagado) saem do buffer e ficam
  no log: reenviá-los nunca adiantaria.
