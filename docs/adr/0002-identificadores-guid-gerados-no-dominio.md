# ADR 0002 — Identificadores Guid gerados no domínio

- **Estado:** aceite (semana 1)

## Contexto

Os gateways trabalham sem ligação ao servidor e as entidades criam filhos em memória (um silo cria os
seus cabos e sensores) antes de qualquer gravação.

## Decisão

Todas as chaves primárias são `Guid`, criadas no construtor da entidade (`Guid.NewGuid()`). Na
configuração do EF Core usa-se `ValueGeneratedNever()`.

## Consequências

- Um objecto tem identidade desde que nasce: é possível ligar entidades antes de gravar.
- Nunca há colisões entre dados criados em sítios diferentes.
- Um Guid ocupa 16 bytes (contra 4 de um `int`) e índices sobre Guid aleatórios fragmentam mais. Na
  tabela `Leituras` isso é mitigado porque o Guid do sensor é seguido da data (a inserção é quase
  sempre "no fim" de cada sensor).
