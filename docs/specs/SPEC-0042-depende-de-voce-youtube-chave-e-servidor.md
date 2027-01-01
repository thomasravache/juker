---
id: SPEC-0042
title: Depende de você: YouTube, chave e servidor
tier: epic
type: feature
status: approved
created: 2026-12-24
depends_on: []
adrs: [ADR-0022, ADR-0024, ADR-0025, ADR-0028]
external: []
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:88601ff6d6693f8daebdc8c1897fa2f3ece6a6d037ab465c8932b3f4d3d6bd28;emendas=1
---

# SPEC-0042 — Depende de você: YouTube, chave e servidor (Épico)

## 1. Visão
O que falta para o Juker sair desta máquina e tocar num bar de verdade, e que só o dono pode fazer: testar o YouTube na TV do bar, criar a chave gratuita e escolher as músicas, e contratar o servidor e o domínio. Cada spec traz o passo a passo pronto; nenhuma trava as outras do projeto.

## 2. Escopo
**Objetivos (dentro do escopo):**
- Teste de uma hora com o YouTube na TV do bar, com resultado escrito e decisão (SPEC-0043).
- Chave gratuita do YouTube e catálogo de verdade, com pelo menos 300 músicas (SPEC-0044).
- Servidor dividido com outros apps, publicação pelo GitHub Actions com a assinatura do dono, cópia cifrada fora do servidor, painel e avisos (SPEC-0059 a SPEC-0062), tudo conferido no servidor de verdade (SPEC-0006).

**Não-objetivos (fora do escopo):**
- Publicar sem o dono, ambiente de testes no ar e mais de um servidor: só se o piloto der certo.
- Assinar serviço, criar conta, comprar domínio ou digitar segredo no lugar do dono.

## 3. Arquitetura Alvo
**Contexto:** projeto existente. Nenhuma tela muda. Um servidor pequeno roda o mesmo pacote que a SPEC-0035 testa nesta máquina.

- **O que o agente faz:** arquivos de instalação, roteiros, conferências e testes, tudo sem chave nem conta.
- **O que o dono faz:** o teste na TV, as contas, os pagamentos e os segredos, que ficam só no arquivo `.env` do servidor e nunca passam pelo chat.

**Decisões (ADRs):** ADR-0022 (registro de acesso), ADR-0024 (YouTube), ADR-0025 (execução num servidor só) e ADR-0028 (publicação pelo GitHub Actions num servidor dividido).

**Regras de arquitetura a garantir (G3):** N/A — nenhuma regra de código nova.

## 4. Decomposição
| Spec | Título | Tier | Tipo | Tamanho | Depende de | Consome contrato de |
|---|---|---|---|---|---|---|
| SPEC-0043 | Testar o YouTube na TV do bar | lite | feature | S | — | — |
| SPEC-0044 | Chave do YouTube e catálogo de verdade | lite | feature | S | SPEC-0036, SPEC-0043 | — |
| SPEC-0059 | Servidor dividido, protegido e com uma entrada só | full | foundation | M | — | — |
| SPEC-0060 | Publicar pelo GitHub Actions com assinatura e volta | full | foundation | M | SPEC-0059 | — |
| SPEC-0061 | Cópia provada todo dia, cifrada e guardada fora do servidor | full | foundation | M | SPEC-0059 | — |
| SPEC-0062 | Painel do servidor e avisos de fora | full | foundation | M | SPEC-0059 | — |
| SPEC-0006 | Servidor, domínio e segredos: a conferência no servidor de verdade | full | foundation | M | SPEC-0008, SPEC-0036 e, para fechar, SPEC-0059 a SPEC-0062 | — |

## 5. Estratégia de Entrega
- **Ambientes:** um só no ar, o servidor que o dono já paga. Quem confere é a SPEC-0006.
- **Entrega por onda:** fora do piloto automático: o dono pede cada spec, e nunca com o piloto ligado, porque spec parada à espera de uma pessoa ocupa uma das duas vagas. A SPEC-0043 pode ser feita já; a SPEC-0044, depois da primeira noite ensaiada; a SPEC-0006, por último. **Exceção:** as SPEC-0059 a SPEC-0062 podem ser construídas no piloto automático, uma depois da outra, porque nada nelas espera o dono. O que é feito no servidor, nas contas e no domínio fica para a SPEC-0006, com o dono.
- **Teste da TV antes de tudo:** a página pronta em `docs/specs/anexos/SPEC-0043-teste-tv.html` já responde se o YouTube toca na TV do bar, sem esperar nenhuma spec.
- **Feature flags:** N/A — o Juker só fica acessível quando o dono liga o servidor.
- **Rollback:** voltar para a versão anterior com o comando da SPEC-0035; desligar o servidor tira tudo do ar.
- **Métricas de sucesso pós-release:** as do épico SPEC-0010, medidas nas quatro primeiras sextas.

## 6. Riscos & Mitigações
- O teste na TV reprovar o YouTube — descobrir cedo custa uma hora; a decisão "Parar e rever o ADR-0024" está prevista na SPEC-0043.
- Chave ou senha vazar — segredos só no `.env`, com o CI recusando segredo no repositório (ADR-0016).
- Servidor perder os dados — cópia diária, provada, cifrada e guardada fora do servidor (SPEC-0061).
- Dado do YouTube guardado por mais de 30 dias — a SPEC-0038, que o renova, precisa estar pronta até 30 dias depois da primeira importação de verdade (SPEC-0044).

## 7. Critérios de Aceite do Épico
- [ ] O resultado do teste na TV do bar está escrito e termina com uma decisão — SPEC-0043:IT-01
- [ ] O catálogo de verdade tem pelo menos 300 músicas, 60 delas da casa — SPEC-0044:IT-01
- [ ] O servidor responde pelo domínio com HTTPS e a cópia de segurança restaura os dados — SPEC-0060:IT-01, SPEC-0061:IT-02 e, no servidor de verdade, a lista do G6 da SPEC-0006

## 8. Questões em Aberto
Nenhuma

## 9. Aprovação (H1)
Uma aprovação humana cobre o épico e as specs filhas apresentadas junto com ele. Registrada no frontmatter (`approved_by`, `approved_at`) do épico e de cada filha.

## 10. Registro de Impedimentos
<!-- Problemas que envolvem várias filhas (conflito de integração da onda, CI quebrado, decisão transversal). Impedimento que trava uma filha específica vai na própria filha. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## 11. Relatório de Entrega
<!-- Preenchido ao fechar o épico: o que foi entregue, como (ondas e deploys com versão/data), resultado dos critérios de aceite com os testes que os provam, métricas pós-release, pendências como novas specs. `spec_graph.py report SPEC-0042` ajuda a montar. -->

## 12. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| escopo | 2027-01-01 | Entram as SPEC-0059 a SPEC-0062: servidor dividido, publicação pelo GitHub Actions com assinatura, cópia fora do servidor e painel. Elas podem ser construídas no piloto automático. A SPEC-0006 fica com a conferência no servidor de verdade | O dono escolheu usar o servidor que já paga e publicar pelo GitHub Actions (ADR-0028) | SPEC-0006 | thomas, 2027-01-01 |
