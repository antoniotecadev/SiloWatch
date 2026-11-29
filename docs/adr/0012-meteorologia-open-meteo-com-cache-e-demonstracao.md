# ADR 0012 — Meteorologia do Open-Meteo, com cache e previsão de demonstração

- **Estado:** aceite (semana 5)
- **Requisitos:** RF-23, RF-24, HU-04; risco "API de meteorologia indisponível na demo" (secção 11)

## Contexto

A recomendação de arejamento (RN-06) precisa da temperatura, da humidade e da chuva previstas para as
próximas 48 h em cada unidade. A demonstração não pode parar se o serviço de meteorologia ou a internet
falharem. E a meteorologia real de Benguela em Novembro (24–26 °C, 75–87% de humidade) quase nunca tem horas
favoráveis: o resultado correcto é "não arejar", o que não mostra uma janela recomendada.

## Decisão

- **Open-Meteo** (`api.open-meteo.com`): gratuito, sem chave, previsão hora a hora. Pede-se 3 dias a partir da
  meia-noite UTC. O pedido leva só as coordenadas da unidade.
- **Cache na base de dados** (tabela `LeiturasExteriores`, uma linha por unidade e hora). Só se pede de novo
  se a previsão tiver mais de 1 h. Um `MeteorologiaWorker` actualiza de hora a hora.
- **Se o serviço falhar:** usa-se a última previsão guardada (o ecrã diz "última previsão guardada"). Se não
  houver nenhuma, usa-se a previsão de demonstração como reserva, e a fonte diz isso. Depois de uma falha,
  espera-se 10 minutos antes de tentar outra vez, para as páginas não ficarem lentas sem internet.
- **Previsão de demonstração** (`PrevisaoDemonstracao`): determinística e sem rede, com noites frescas e secas
  e uma tarde de chuva no segundo dia. O Técnico ou o Administrador alternam entre "Real" e "Demonstração"
  no ecrã (ou com `PUT /api/demo/meteorologia`). Por omissão é "Real" (`Meteorologia:Fonte`).
- O ecrã mostra sempre a fonte e a hora da previsão.

## Consequências

- Com a meteorologia real, a recomendação mais frequente em Benguela é "não arejar", com a explicação (ar mais
  quente do que o grão, ou húmido). É o comportamento certo; a demonstração mostra os dois casos.
- A alternância Real/Demonstração fica em memória: ao reiniciar a API volta a `Meteorologia:Fonte`.
- Os testes de integração usam a previsão de demonstração, para não dependerem da internet.
