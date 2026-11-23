# ADR 0005 — Idempotência pela chave primária (SensorId, DataHora)

- **Estado:** aceite (semana 2)
- **Requisitos:** RF-09, RNF-07, RNF-08

## Contexto

Com internet instável, o gateway reenvia lotes sempre que não tem a certeza de que chegaram (por
exemplo, a API gravou mas a resposta perdeu-se). Reenviar não pode criar leituras repetidas.

## Decisão

- A tabela `Leituras` tem a chave primária composta e *clustered* `(SensorId, DataHora)`.
- `DataHora` guarda-se em UTC e ao segundo (`datetimeoffset(0)`). A entidade normaliza a data
  (`Leitura.NormalizarDataHora`) para a comparação em memória coincidir com a da base de dados.
- O `IngestaoService` tira os duplicados do próprio lote, procura numa só consulta os pares que já
  existem nesse intervalo de tempo e grava só os novos. A resposta diz quantas leituras foram gravadas,
  duplicadas e rejeitadas.
- Se dois pedidos iguais chegarem ao mesmo tempo, o segundo choca com a chave primária. A API responde
  409 e o gateway tenta de novo; nessa altura as leituras contam como duplicadas.

## Consequências

- A chave primária serve também de índice para as consultas principais (série de um sensor, última
  leitura de um sensor).
- Um sensor não pode ter duas leituras no mesmo segundo, o que é aceitável com leituras de 10 em 10 minutos.
- `Qualidade` guarda-se como `tinyint` para poupar espaço numa tabela que cresce depressa.
- Quando o volume crescer, considerar partição por mês ou um índice *columnstore* (já previsto na secção 7
  do documento de requisitos).
