# ADR 0007 — OPC UA com a biblioteca oficial, linha 1.5

- **Estado:** aceite (semana 2)
- **Requisitos:** RF-06, RNF-01

## Contexto

O OPC UA é a ponte natural entre a automação (PLCs S7-1500, WinCC) e o .NET. A OPC Foundation publica
a biblioteca `OPCFoundation.NetStandard.Opc.Ua.Client` em duas linhas: a 1.5 (madura) e a 2.0 (recente,
com muitas mudanças de API, por exemplo um `ITelemetryContext` obrigatório).

## Decisão

- Usar a versão **1.5.378.196**, com as APIs não obsoletas (`SelectEndpointAsync`,
  `new DefaultSessionFactory(telemetria)`).
- O `OpcUaConector` mantém uma sessão aberta entre rondas e reabre-a se cair. Lê todos os nós numa só
  chamada `ReadValues`.
- Aceita endereços com índice (`ns=3;s=...`) ou com o URI do namespace (`nsu=...;s=...`). O segundo é
  mais robusto, porque não muda se o servidor reordenar os namespaces.
- Usa a hora da recolha, e não o `SourceTimestamp`, como `DataHora` da leitura.
- Para testes, o servidor de simulação **OPC PLC** da Microsoft (imagem Docker gratuita) com os nós
  do silo S4 em `docker/opcua/silo-s4.json`.

## Consequências

- Verificado de ponta a ponta: o gateway leu os 48 nós do OPC PLC e os valores chegaram à base de dados.
- Migrar para a 2.0 mais tarde fica confinado a um ficheiro (`OpcUaConector.cs`).
- Os valores do OPC PLC são fixos; o simulador continua a ser a fonte principal da demonstração.
- Ainda por testar com equipamento real: segurança `Basic256Sha256`, certificados confiáveis e
  utilizador com permissões só de leitura.
