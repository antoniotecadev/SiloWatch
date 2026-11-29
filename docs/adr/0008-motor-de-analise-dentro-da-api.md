# ADR 0008 — Motor de análise: regras no domínio, execução dentro da API

- **Estado:** aceite (semana 3)
- **Requisitos:** RF-14 a RF-19, RNF-11, RNF-14, RNF-15

## Contexto

O documento de requisitos previa um projecto `SiloWatch.Analysis` (Worker Service + Hangfire) separado
da API. O motor tem de correr a cada lote recebido e de hora a hora (RF-14), e um alerta crítico tem de
chegar ao ecrã em menos de 1 minuto (RNF-11).

## Decisão

- **As regras são funções puras no domínio** (`Domain/Analise/MotorAnalise.cs`, `GestorAlertas.cs`):
  recebem leituras e parâmetros e devolvem resultados. Não sabem que existe base de dados, por isso
  testam-se em milissegundos e com o simulador verdadeiro.
- **A execução fica dentro do processo da API**, num `BackgroundService` (`MotorAnaliseWorker`):
  - a ingestão põe o silo numa fila em memória (`FilaAnalise`, um `Channel`) e responde logo ao gateway;
  - o worker analisa os silos da fila, um de cada vez;
  - há também uma ronda periódica de todos os silos (`Analise:IntervaloMinutos`, 60 por omissão), que
    apanha os sensores que deixaram de enviar.
- Um `SemaphoreSlim` garante que nunca há duas análises em simultâneo, e um índice único filtrado
  (`SensorId, Regra` com `Estado <> 'Resolvido'`) garante na base de dados a regra RN-10.
- As janelas de análise contam a partir da **leitura mais recente do silo**, e não de "agora": com a
  internet em baixo, o silo aparece "sem comunicação" em vez de 48 sensores "avariados".

## Consequências

- Menos um processo e um contentor para instalar e vigiar. Sem Hangfire, sem tabelas extra.
- A fila está em memória: se a API reiniciar, os pedidos pendentes perdem-se. Não faz mal, porque a
  ronda periódica corre logo no arranque.
- Se o volume crescer (RNF-08: 50 silos × 100 sensores), o motor pode passar para um processo próprio
  sem mexer nas regras: basta mover o worker e trocar a fila em memória por uma fila partilhada.
