# ADR 0009 — Notificações por canais trocáveis; email com SmtpClient e Mailpit

- **Estado:** aceite (semana 3)
- **Requisitos:** RF-21

## Contexto

Os alertas têm de chegar por email conforme a severidade e o perfil; SMS e WhatsApp entram como
"interface com implementação simulada". Na demonstração, ninguém quer depender de uma conta de email
real nem de internet.

## Decisão

- A aplicação só conhece a interface `ICanalNotificacao`. A Infrastructure tem três implementações:
  `CanalEmail` (SMTP), `CanalSmsSimulado` e `CanalWhatsAppSimulado` (escrevem no log).
- Quem recebe o quê (`NotificacaoService`):
  - alerta operacional de Atenção → Gestor e Operador, por email;
  - alerta operacional Crítico → Gestor e Operador, por email, SMS e WhatsApp;
  - alerta técnico (sensor avariado) → Técnico da TECNIMIL, por email.
- Notifica-se quando o alerta nasce e quando sobe de severidade. Cada envio fica na tabela
  `Notificacoes` (canal, destino, estado, erro).
- O email usa o `SmtpClient` do próprio .NET, e não o MailKit previsto no documento: chega para SMTP
  simples e evita uma dependência nova. Trocar é escrever outra classe `ICanalNotificacao`.
- Na demonstração, o SMTP é o **Mailpit** (contentor `mailpit` no `docker-compose.yml`): recebe todos os
  emails e mostra-os em <http://localhost:8025>, sem os enviar para fora.
- Até haver utilizadores (semana 4), os destinatários vêm da configuração (`Notificacoes:Destinatarios`).

## Consequências

- Sem `Email:Servidor` configurado, os emails são escritos no log e registados como "Simulada".
- Uma falha de envio fica registada como "Falhou" e não interrompe a análise.
- O escalonamento (RN-11) foi acrescentado na semana 6: um alerta Crítico não reconhecido vai ao Gestor
  ao fim de 2 h e ao Director ao fim de 6 h (`EscalonamentoWorker`, `NotificacaoService.EscalarAsync`).
