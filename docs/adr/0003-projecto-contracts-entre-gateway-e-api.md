# ADR 0003 — Projecto Contracts entre o gateway e a API

- **Estado:** aceite (semana 2)
- **Requisitos:** RF-08, RF-09

## Contexto

O gateway e a API são programas diferentes, instalados em máquinas diferentes, que trocam JSON. Se cada
um tiver as suas próprias classes, uma alteração de um lado (um campo renomeado) só se descobre em
produção. O gateway não deve depender do domínio nem do EF Core (seria código e pacotes desnecessários
num computador de fábrica).

## Decisão

Criar `SiloWatch.Contracts`, com os objectos que viajam (`LoteLeituras`, `LeituraEnvio`,
`ResultadoIngestao`, `ConfiguracaoGateway`...), as rotas, o nome do cabeçalho da chave e as opções de
JSON (camelCase, enums como texto). O Contracts depende só de `SiloWatch.Connectors`, para reutilizar
`QualidadeLeitura` e `TipoConector`. A API e o gateway referenciam o Contracts.

## Consequências

- Uma alteração incompatível no contrato parte a compilação dos dois lados.
- Gateways antigos no terreno continuam a precisar de compatibilidade: um campo novo deve ser opcional,
  e uma alteração incompatível exige uma rota nova (por exemplo `/api/v2/gateway/...`).
- A documentação de arquitectura original não previa este projecto; é uma decisão desta semana.
