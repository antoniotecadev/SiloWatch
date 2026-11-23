# SiloWatch

Plataforma de decisão para armazenamento de grão. Lê os sensores de temperatura dos silos
(de qualquer marca, sem escrever na rede da fábrica), prevê pontos quentes, recomenda o
arejamento e indica que silo escoar primeiro.

Projecto desenvolvido por um estudante da 42 Luanda. Estado actual: **semana 1 de 6**.

## Arquitectura

| Projecto | Responsabilidade |
| --- | --- |
| `SiloWatch.Domain` | Entidades e regras de negócio, sem dependências |
| `SiloWatch.Application` | Casos de uso (cadastros) |
| `SiloWatch.Infrastructure` | EF Core e SQL Server |
| `SiloWatch.Connectors` | Contrato `IConectorLeitura` e simulador de sensores |
| `SiloWatch.Api` | API ASP.NET Core (minimal APIs), OpenAPI + Scalar |
| `tests/SiloWatch.Domain.Tests` | Testes xUnit do domínio e do simulador |

## Pré-requisitos

- .NET SDK 10
- Docker Desktop (ou Docker Engine)
- Ferramenta do EF Core: `dotnet tool install --global dotnet-ef`

## Arrancar pela primeira vez

```bash
# 1. Base de dados
cp .env.example .env
docker compose up -d sqlserver

# 2. Primeira migração (só uma vez; gera ficheiros que vão para o Git)
dotnet ef migrations add Inicial \
  --project src/SiloWatch.Infrastructure \
  --startup-project src/SiloWatch.Api \
  --output-dir Persistencia/Migracoes

# 3. API
dotnet run --project src/SiloWatch.Api
```

Abre <http://localhost:5080/scalar> para experimentar a API. Na primeira execução são criados
dados de demonstração: uma moagem em Benguela (4 silos de milho) e um armazém no Lobito (2 silos de trigo).

Para correr tudo em contentores (como na VPS): `docker compose up --build` e abre <http://localhost:8080/scalar>.

## Testes

```bash
dotnet test
```

## Notas para a VPS

- O SQL Server em Docker precisa de uma VPS **x86_64** (não ARM) com pelo menos **2 GB de RAM**.
- A porta 1433 só fica acessível dentro da VPS (`127.0.0.1`). Nunca a abras para a internet.
- Muda a palavra-passe no `.env` e não o envies para o Git (já está no `.gitignore`).
