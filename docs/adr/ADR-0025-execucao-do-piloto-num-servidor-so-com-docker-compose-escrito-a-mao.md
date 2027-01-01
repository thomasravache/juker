---
id: ADR-0025
title: Execução do piloto num servidor só, com Docker Compose escrito à mão
status: accepted
origin: decision
date: 2026-12-24
pillars: [entrega, resiliencia]
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes: ADR-0009
superseded_by:
enforced_by: Testes do pacote na SPEC-0035 e do ensaio na SPEC-0036
---

# ADR-0025 — Execução do piloto num servidor só, com Docker Compose escrito à mão

> **Mudou em 2027-01-01:** a publicação passa pelo GitHub Actions, com a imagem no GHCR e cada versão assinada pelo dono; no servidor, um Caddy comum atende a internet e o do pacote fica só por dentro (ADR-0028). O resto continua valendo.

## Contexto e Problema
O ADR-0009 previu dois servidores, imagens publicadas no GHCR, deploy automático pelo GitHub Actions e um `docker-compose` gerado pelo Aspire. O piloto é um bar, com um desenvolvedor. A infraestrutura está parada há 85 dias à espera de conta e domínio, e a imagem publicada hoje é pública. Qual é o menor caminho seguro para pôr o Juker no ar e trazê-lo de volta quando algo falhar?

## Direcionadores da Decisão
- Poder testar o pacote inteiro nesta máquina, antes de existir servidor.
- Uma pessoa sozinha entende todos os arquivos e recupera o serviço em até 4 h.
- Nada publicado na internet sem necessidade.
- Custo mínimo.

## Opções Consideradas
- Um servidor, `compose.yaml` escrito à mão, Caddy na frente e scripts curtos
- Dois servidores, compose gerado pelo Aspire e deploy pelo GitHub Actions (ADR-0009)
- Plataforma gerenciada de contêineres com Postgres gerenciado

## Resultado da Decisão
**Opção escolhida:** "um servidor com `compose.yaml` escrito à mão", porque é o único caminho testável por inteiro nesta máquina e cabe em oito arquivos curtos.

Regras:
- Três serviços: `juker`, `postgres:18` e `caddy`. Só o Caddy publica portas. O certificado é automático.
- A imagem é feita com `dotnet publish -t:PublishContainer` e levada para o servidor por SSH. Não há registro de imagens nem publicação pelo CI, que só monta a imagem para conferir.
- O Juker aplica as próprias migrations ao subir. Migration é sempre compatível com a versão anterior.
- Atualizar é um script: cópia do banco, imagem nova, espera de `/health/ready` por 90 s e volta sozinha para a anterior se não ficar pronto. Só fora do horário do bar.
- Cópia do banco todo dia às 04:30, com as 14 mais novas guardadas, e uma cópia fora do servidor levada por script. Restauração testada no pacote.
- Continuam valendo RPO de 24 h e RTO de 4 h (ADR-0018).
- Segredos ficam só no `.env` do servidor, com permissão 600. Não há segredo no GitHub.
- Avisos de problema saem por webhook. A exportação de métricas (OTLP) só liga com endereço configurado.
- O Aspire fica só para desenvolver e para os testes E2E.
- Produção exige `Juker:PublicUrl` e `Juker:Contact`: sem elas o serviço não sobe.

**Gatilho para rever:** segundo bar pagante, segunda pessoa publicando, ou mais de uma atualização por semana.

### Consequências
- **Boa**, porque o pacote fica pronto e testado antes de existir servidor, e a infraestrutura deixa de travar o resto.
- **Boa**, porque nada vai para um registro público.
- **Ruim**, porque não há ambiente de teste no ar; o ensaio geral roda no pacote, nesta máquina.
- **Ruim**, porque um servidor só significa que a noite para se ele cair; a TV segura com a reserva da playlist da casa.
- **Ruim**, porque atualizar depende de uma pessoa rodar o script.

### Confirmação (G3)
Testes da SPEC-0035: subir, portas publicadas, `/_test` fechado, cópia, restauração e volta de versão. O servidor de verdade é a SPEC-0006.

## Prós e Contras das Opções
| Critério (peso) | Um servidor + compose à mão | Dois servidores + Aspire + CD | Plataforma gerenciada |
|---|---|---|---|
| Testável sem conta nenhuma (5) | 5 | 2 | 1 |
| Fácil de entender e recuperar (4) | 5 | 3 | 4 |
| Custo no piloto (4) | 5 | 4 | 2 |
| Pouco trabalho de operação (3) | 3 | 3 | 5 |
| Pronto para crescer (2) | 2 | 4 | 5 |
| **Total ponderado (de 90)** | **78** | **55** | **54** |

## Mais Informações
- Imagem sem Dockerfile pelo SDK do .NET — https://learn.microsoft.com/en-us/dotnet/core/containers/overview (consultado em 2026-12-24).
- HTTPS automático do Caddy — https://caddyserver.com/docs/automatic-https (consultado em 2026-12-24).
- Referência do arquivo Compose — https://docs.docker.com/reference/compose-file/ (consultado em 2026-12-24).
- `pg_dump` no PostgreSQL 18 — https://www.postgresql.org/docs/18/app-pgdump.html (consultado em 2026-12-24).
- O Aspire também gera Docker Compose — https://aspire.dev/deployment/docker-compose/ (consultado em 2026-12-24).
- Relacionados: substitui o ADR-0009; muda regras do ADR-0004 (quem aplica as migrations), do ADR-0010 (avisos), do ADR-0016 (onde ficam os segredos), do ADR-0018 (destino da cópia) e do ADR-0019 (de dois servidores para um).
