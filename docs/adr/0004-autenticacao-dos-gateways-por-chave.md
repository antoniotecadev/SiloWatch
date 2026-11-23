# ADR 0004 — Autenticação dos gateways por chave com hash SHA-256

- **Estado:** aceite (semana 2)
- **Requisitos:** RNF-05

## Contexto

Cada gateway tem de se identificar perante a API com uma credencial própria e revogável, sem segredos
no código. Os gateways são programas, não pessoas: não fazem login interactivo.

## Decisão

- A API gera uma chave aleatória de 256 bits (prefixo `swg_`) quando o gateway é criado ou quando a
  chave é regenerada, e mostra-a **uma única vez**.
- A base de dados guarda só o hash SHA-256 (`char(64)`, índice único).
- O gateway envia a chave no cabeçalho `X-Api-Key`. Um `AuthenticationHandler` do ASP.NET Core
  (esquema `ChaveGateway`) calcula o hash, encontra o gateway activo e põe o seu Id numa *claim*. Os
  endpoints do gateway exigem a política `Gateway`.
- O Id do gateway vem sempre da chave, nunca do corpo do pedido. Um gateway só grava leituras de
  sensores da sua unidade.

SHA-256 e não bcrypt/PBKDF2: com 256 bits aleatórios não há ataque de dicionário possível, e um hash
determinístico permite encontrar o gateway com um índice, sem percorrer a tabela.

## Consequências

- Revogar = regenerar a chave ou desactivar o gateway; o efeito é imediato.
- Sem TLS, a chave viaja em claro. Em produção a API tem de estar atrás de HTTPS (RNF-03).
- Na semana 4, os utilizadores (ASP.NET Core Identity) terão outro esquema de autenticação, ao lado deste.
