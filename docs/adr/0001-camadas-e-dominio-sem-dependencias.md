# ADR 0001 — Camadas e domínio sem dependências

- **Estado:** aceite (semana 1)
- **Requisitos:** RNF-14, RNF-15

## Contexto

As regras de análise (limites, velocidade de subida, índice de risco) são o valor do produto e têm de
ter pelo menos 80% de cobertura de testes. A TECNIMIL pode, no futuro, querer outra base de dados ou
outra interface (por exemplo, uma app móvel).

## Decisão

A solução divide-se em camadas: Domain → Application → Infrastructure / Api. O projecto
`SiloWatch.Domain` não referencia nenhum pacote nem outro projecto. As entidades protegem o seu estado
(`private set`, construtores que validam) e lançam `DomainException` quando uma regra é violada. A API
converte essa excepção em 400.

## Consequências

- Os testes do domínio correm em milissegundos, sem base de dados.
- Os enums que viajam até ao gateway (`QualidadeLeitura`, `TipoConector`) existem duas vezes (no
  domínio e nos conectores). A conversão é explícita (`ConversoresEnum`) e um teste garante que os nomes
  coincidem.
- Há mais projectos e mais ficheiros do que numa aplicação de uma só camada.
