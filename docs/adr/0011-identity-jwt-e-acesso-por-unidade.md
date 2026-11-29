# ADR 0011 — ASP.NET Core Identity, JWT e acesso por unidade verificado na API

- **Estado:** aceite (semana 4)
- **Requisitos:** RF-34, RF-35, RNF-04, RNF-05, HU-12

## Contexto

Há cinco perfis (Administrador, Director, Gestor, Operador, Técnico) e cada pessoa só pode ver os dados
das suas unidades. O RNF-05 exige que isso seja garantido "em todas as rotas da API, não só no ecrã".

## Decisão

- **Utilizadores com o ASP.NET Core Identity** (`AddIdentityCore`, sem páginas nem cookies): hash PBKDF2,
  política de palavras-passe e bloqueio de 15 minutos após 5 tentativas. Mensagens em português.
- **JWT assinado com HMAC-SHA256**, válido 8 horas, com `sub`, `name`, `email` e `perfil`. A chave vem
  de `Jwt:Chave` (variável de ambiente em produção); sem ela, a API não arranca.
- **Perfis como políticas** (`Politicas.cs`): Utilizador, Operacao, Gestao, Tecnico, Administracao.
  O Director só lê.
- **Acesso por unidade** numa tabela `UtilizadoresUnidades`. Administrador e Técnico (TECNIMIL) vêem tudo.
  - Endpoints com um Id na rota usam o filtro `.ComAcesso(Recurso.Silo, "siloId")`, que descobre a
    unidade do recurso e responde **403** se o utilizador não lhe tiver acesso.
  - Listas (clientes, unidades, painel, alertas) e eventos em tempo real são filtrados pelo `ControloAcesso`.
- **Quem faz uma operação vem do token**, nunca do corpo do pedido (ex.: quem reconheceu um alerta).
- As notificações vão para os utilizadores com o perfil certo e acesso à unidade do silo.

## Consequências

- Um utilizador desactivado deixa de conseguir entrar, mas um token já emitido vale até expirar
  (no máximo 8 h). O BFF confirma a sessão em `GET /api/auth/eu` a cada página carregada.
- Os testes de integração fazem login com os utilizadores de demonstração e testam 401, 403 por perfil
  e 403 por unidade.
