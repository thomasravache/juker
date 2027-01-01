---
id: SPEC-0056
title: Gênero das músicas no catálogo
tier: full
type: feature
user_facing: false
security: none
status: implemented
created: 2026-12-30
parent: SPEC-0053
depends_on: []
consumes_contract: []
contract_version: 1
touches: ["src/Modules/Venues/Juker.Modules.Venues.Contracts/**", "tests/Juker.Modules.Venues.UnitTests/**", "src/Modules/Catalog/Juker.Modules.Catalog/Domain/Media.cs", "src/Modules/Catalog/Juker.Modules.Catalog/Infrastructure/Sheet/**", "src/Modules/Catalog/Juker.Modules.Catalog/Infrastructure/Persistence/**", "src/Modules/Catalog/Juker.Modules.Catalog/Features/ImportSongs/**", "src/Modules/Catalog/Juker.Modules.Catalog/Cli/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**", "docs/piloto.md"]
adrs: [ADR-0022, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-30
approved_via: chat
approved_contract: sha256:23f97572109949335eb728b0b0c1c5d6209d8db9eb5d30a395b125ca8355ce85;emendas=0
---

# SPEC-0056 — Gênero das músicas no catálogo

## 1. Visão Geral
Cada música do catálogo passa a poder ter um ou mais gêneros, como Rock ou Sertanejo. O gênero vem da planilha: quem monta o catálogo diz o gênero da playlist inteira num comando e, se quiser, corrige linha a linha. Nada muda para o cliente ainda.

## 2. Motivação & Escopo
**Motivação:** para um bar de rock mostrar só rock, o Juker precisa saber o gênero de cada música. O YouTube não informa isso de forma confiável, e deduzir pelo título é proibido pela regra da API.

**Objetivos (dentro do escopo):**
- Lista fixa de 14 gêneros, igual para todos os bares.
- Coluna `genero` na planilha do `import-catalog`, opcional.
- Opção `--genre` no `youtube-csv`, que marca a playlist inteira.

**Não-objetivos (fora do escopo):**
- Filtrar o que o cliente vê: SPEC-0057.
- Mudar o gênero pelo painel: o catálogo é um só para todos os bares, e a mudança de um valeria para os outros.
- Dar gênero a vídeo que veio de busca ou de link do YouTube.
- Gênero criado pelo bar, com texto livre.

## 3. Dependências
- **Implementações necessárias:** N/A — a planilha (SPEC-0015) e o `youtube-csv` (SPEC-0016) já estão prontos.
- **Contratos consumidos:** N/A — tudo já implementado.
- **Pré-requisitos externos:** N/A — construída e testada sem chave e sem internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O tipo da música (`MediaKind`) já segue este caminho: coluna na planilha, opção no `youtube-csv` e campo em `Media`.

**Decisão:** o gênero copia o caminho do tipo. É um conjunto fechado, guardado num número só. Fica no `.Contracts` do Venues, porque o bar também escolhe gêneros e o Catalog já enxerga esse projeto.

**Justificativa:** lista fechada não tem "Rock", "rock n roll" e "Roque" como três coisas. Num número só, comparar os gêneros da música com os do bar é uma conta simples no banco.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** texto livre (erro de digitação esconderia música); tabela de gêneros (mais uma tela para cuidar); gênero pela categoria do YouTube (quase tudo é só "Música").

**ADRs:** ADR-0022 (o catálogo não é separado por bar) e ADR-0024 (dado escolhido por uma pessoa).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — uma coluna a mais na mesma importação.
- **Segurança:** N/A — só quem tem acesso ao servidor importa.
- **Privacidade e dados pessoais:** N/A — dado de música.
- **Disponibilidade e resiliência:** linha com gênero errado recusa a planilha inteira, como os outros erros — IT-01.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** nenhuma chamada a mais ao YouTube — IT-02.

## 6. Artefato A — Contrato
**Interface:** a planilha do catálogo ganha uma sétima coluna, `genero`, que pode faltar.
O comando `youtube-csv` ganha `--genre`, que preenche essa coluna em todas as linhas.
Planilha antiga continua valendo e não apaga gênero já gravado.
A lista de gêneros é fixa e igual para todos os bares.
Os textos entre aspas são finais.

```csharp
// Juker.Modules.Venues.Contracts. Os números não mudam: são eles que ficam no banco.
[Flags]
public enum Genres
{
    None = 0, Rock = 1, Pop = 2, Sertanejo = 4, Samba = 8, Mpb = 16, Forro = 32, Funk = 64, Rap = 128,
    Electronic = 256, Reggae = 512, Axe = 1024, Brega = 2048, Gospel = 4096, BluesJazz = 8192,
}
public static class GenreList
{
    public static IReadOnlyList<GenreName> All { get; }   // na ordem da tabela
    public static Genres? Read(string text);              // "rock, pop" → os dois; vazio → None; algum desconhecido → nulo
    public static string Write(Genres genres);            // "rock,pop", na ordem da tabela
}
public sealed record GenreName(Genres Genre, string Slug, string Name);
```

| Na planilha e no comando | Na tela |
|---|---|
| `rock` | "Rock" |
| `pop` | "Pop" |
| `sertanejo` | "Sertanejo" |
| `samba` | "Samba e pagode" |
| `mpb` | "MPB" |
| `forro` | "Forró e piseiro" |
| `funk` | "Funk" |
| `rap` | "Rap e trap" |
| `eletronica` | "Eletrônica" |
| `reggae` | "Reggae" |
| `axe` | "Axé" |
| `brega` | "Brega e arrocha" |
| `gospel` | "Gospel" |
| `blues-jazz` | "Blues e jazz" |

**Leitura:** separa por vírgula, tira os espaços das pontas e ignora acento, maiúscula e repetição. Só vale o texto da primeira coluna.

**`import-catalog`:**
- Aceita os dois cabeçalhos: o de hoje e `titulo;artista;tipo;youtube;duracao;casa;genero`. Cada linha precisa ter o número de colunas do cabeçalho; o erro diz esse número: "são 7 colunas, e esta tem 6."
- Gênero desconhecido: "gênero inválido. Use rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel ou blues-jazz." É o último erro conferido antes de "vídeo repetido".
- Com a coluna, o gênero da música passa a ser o da linha, e célula vazia a deixa sem gênero. Sem a coluna, música que já existe mantém o que tinha, e música nova entra sem gênero.
- Com a coluna e com linhas sem gênero, a mensagem final ganha " Sem gênero: N."

**`youtube-csv --genre rock,pop`:** escreve o cabeçalho com `genero` e o mesmo valor em toda linha. Sem a opção, a saída é igual à de hoje, com seis colunas. Valor vazio ou desconhecido: "--genre aceita rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel ou blues-jazz.", antes de qualquer chamada ao YouTube e depois dos erros de `--kind` e `--limit`.

**Vídeo de fora:** nasce sem gênero. Se for importado depois, recebe o da planilha. Uma busca, um link ou a conferência diária nunca mudam o gênero.

**Design:** N/A — sem tela.

**Arquivos/módulos afetados:** ver `touches`. `docs/piloto.md` e `docs/operations.md` ganham `--genre` nos exemplos.

**Liberdade de implementação:** nomes internos, coluna, SQL e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Ler gênero | "rock", " Rock , POP ", "forró", "axé,axe" | Rock; Rock e Pop; Forró; Axé | UT-01 |
| Gênero desconhecido | "roque"; "rock,roque"; "samba e pagode" | nulo, sem aceitar a parte certa | UT-01 |
| Ida e volta | cada um dos 14 | `Read(Write(x))` é `x`; nomes e números da tabela | UT-01 |
| Planilha com gênero | sete colunas | cada música com o gênero da linha | UT-02, IT-01 |
| Planilha antiga | seis colunas, música que já tinha gênero | o gênero continua; a nova entra sem | UT-02, IT-01 |
| Célula vazia | sete colunas, gênero vazio em música que tinha | fica sem gênero; "Sem gênero: 1." | IT-01 |
| Linha errada | gênero desconhecido; seis colunas sob cabeçalho de sete | o texto do erro com a linha; nada importado | UT-02, IT-01 |
| Playlist inteira | `--genre rock` | toda linha com `rock`, e a planilha importa | UT-03, IT-02 |
| Sem a opção | `youtube-csv` como hoje | saída idêntica, seis colunas | UT-03 |
| Opção errada | `--genre roque`; `--genre ""` | o texto do erro, sem chamada ao YouTube | IT-02 |
| Música de fora | busca traz o vídeo; depois ele é importado com `pop` | sem gênero; depois Pop; nova busca mantém Pop | IT-01 |

### 6.2 Casos de Abuso
N/A — `security: none`: só comandos de quem já tem acesso ao servidor; nenhuma rota, tela, conta ou dado de pessoa.

### 6.3 Propriedades
Nenhuma — lista fechada de 14 valores, toda conferida no UT-01.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — a planilha de seis colunas e a saída do `youtube-csv` já são presas pelos testes da SPEC-0015 e da SPEC-0016, que continuam verdes sem mudar.

### 7.2 Testes Unitários
- **UT-01** — Dado cada texto dos três primeiros cenários da seção 6.1, quando é lido, então dá o resultado escrito lá; os 14 gêneros têm o texto, o nome e o número do contrato, e cada um lido de volta é ele mesmo.
- **UT-02** — Dado uma planilha com o cabeçalho de sete colunas, quando é lida, então cada linha traz o gênero dela; com o de seis, nenhuma linha traz gênero e a planilha diz que não tem a coluna; "roque" na linha 3 dá "Linha 3: gênero inválido. Use rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel ou blues-jazz."; seis campos sob sete colunas dá "Linha 2: são 7 colunas, e esta tem 6."
- **UT-03** — Dado dois vídeos, quando a planilha é escrita com Rock e Pop, então o cabeçalho termina em `;genero` e as duas linhas em `;rock,pop`; sem gênero, o texto é idêntico ao de hoje.

### 7.3 Testes de Integração
- **IT-01** — Dado o catálogo vazio, quando uma planilha de sete colunas traz "Evidências" com `sertanejo`, "Tempo Perdido" com `rock,pop` e "Garçom" sem gênero, então a saída termina em "Sem gênero: 1." e o banco tem os gêneros certos; a mesma planilha com seis colunas não muda nenhum; com sete e a célula de "Evidências" vazia, só ela perde o gênero; com "roque", nada é importado; um vídeo trazido por busca no YouTube falso nasce sem gênero, importado com `pop` fica com Pop e continua assim depois de outra busca e da conferência diária.
- **IT-02** — Dado a playlist gravada no servidor falso, quando `youtube-csv --genre rock` roda e a saída vai para o `import-catalog`, então todas as músicas ficam com Rock; o número de chamadas ao YouTube é o mesmo de sem a opção; com `--genre roque` e com `--genre ""`, sai o erro, com código 1 e nenhuma chamada.

### 7.4 Testes de Contrato
- N/A — a SPEC-0057, que usa este contrato, depende da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — nenhuma jornada muda; a tela chega com a SPEC-0057.

### 7.6 Outros
- N/A — sem requisito de carga.

**Dublês e dados de teste:** módulos reais; o servidor falso e as gravações do YouTube que a SPEC-0016 e a SPEC-0014 deixaram.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** uma migration no Catalog, com uma coluna nova que nasce 0 (sem gênero).
- **Compatibilidade:** a versão anterior ignora a coluna; planilhas antigas continuam valendo.
- **Observabilidade:** "Sem gênero: N." na saída da importação.
- **Rollback:** reverter o merge; a coluna pode ficar.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: lista e planilha**
- [x] Red: UT-01, UT-02 e UT-03 com a tag `SPEC-0056:<ID>`, falhando porque não há gênero
- [x] Green: `Genres`, `GenreList`, leitura e escrita da coluna
- [x] Refactor e validação (G2/G3)

**Fase 2: banco e comandos**
- [x] Red: IT-01 e IT-02 falhando porque o gênero não é gravado
- [x] Green: migration, importação, `--genre` e exemplos nos documentos
- [x] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [x] Review independente (G4)
- [x] Integração + CI verde (G5) e H2
- [x] G6 N/A: não há ambiente no ar; o deploy é a SPEC-0006
- [x] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 9fe83cd | 2026-12-30 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: unit_venues exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 0 (verde: duration: 11s 668ms); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 161ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 22 aviso(s)) — 328f4fb | 2026-12-31 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:54.65); suítes afetadas 7/14: unit_venues exit 0 (duration: 2s 387ms); unit_catalog exit 0 (duration: 2s 539ms); web exit 0 (duration: 12s 328ms); it_produto exit 0 (duration: 4s 767ms); pacote exit 0 (duration: 5m 35s 977ms); arquitetura exit 0 (duration: 4s 466ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 22 aviso(s)); lint exit 0 () — 3d08c74 | 2026-12-31 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 249ms) — 3d08c74 | 2026-12-31 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: revisor independente: APPROVED em 3d08c74, 0 blocker/major, 1 minor corrigido em af0745a; 43 mutações, 42 pegas — af0745a | 2026-12-31 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:59.46); test exit 0 (duration: 10m 04s 847ms); test_integration exit 0 (duration: 9m 33s 187ms); test_e2e exit 0 (duration: 7m 44s 285ms); arch_test exit 0 (duration: 4s 564ms); security_scan exit 0 ([90m12:13AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — f142e02 | 2027-01-01 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2027-01-01 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2027-01-01 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — b3bf73d (árvore suja) | 2027-01-01 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2027-01-01T02:43:31Z | review | minor | roteiro-incompleto | O exemplo do docs/piloto.md usava --genre rock, e no mesmo guia rock é o lugar do nome do bar: quem o seguisse ao pé da letra poria o nome do bar no gênero. Corrigido em af0745a, com outro gênero no exemplo. |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
A planilha do catálogo aceita uma sétima coluna, `genero`, com um ou mais dos 14 gêneros da lista. O `import-catalog` guarda o gênero de cada música e avisa no fim quantas ficaram sem. O `youtube-csv` ganha `--genre`, que marca a playlist inteira de uma vez. Planilha antiga, sem a coluna, continua valendo e não apaga gênero já gravado. Nada muda nas telas: o filtro do bar chega com a SPEC-0057.

### Como foi feito
Testes em `efdbafd`, `e44133b` e `328f4fb`; esqueleto em `598299b`; código em `4853a2a`, `f1467b4`, `b7f127f`, `0f28487`, `91b7bcd`, `3d08c74` e `af0745a`.

- `Genres` e `GenreList`, em `Venues.Contracts`, são a única lista: a planilha, o comando e os textos de erro saem dela.
- Uma migration que só acrescenta: `catalog.media.genres`, um número, 0 por padrão no banco. A versão anterior do Juker continua gravando.
- "Sem a coluna" mantém o gênero da música; "célula vazia" o tira. Por isso o `youtube-csv` sem `--genre` não escreve a coluna.
- Busca, link e conferência diária não mexem no gênero.
- A revisão quebrou o código de 43 jeitos, e os testes pegaram 42. O que escapou, a vírgula sobrando em "rock,", o contrato não define.
- "forró" e "AXÉ" foram importados dentro da imagem que vai para o servidor: a leitura sem acento depende dela.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Dá o resultado escrito lá; os 14 gêneros têm o texto, o nome e o número do contrato, e cada um lido de volta é ele mesmo | PASS | `GenreListTests.cs`; CI 53077593601 do PR 64 |
| UT-02 | Cada linha traz o gênero dela; com o de seis, nenhuma linha traz gênero e a planilha diz que não tem a coluna; "roque" na linha 3 dá "Linha 3: gênero inválido. Use… | PASS | `SongSheetGenreTests.cs`; CI 53077593601 do PR 64 |
| UT-03 | O cabeçalho termina em `;genero` e as duas linhas em `;rock,pop`; sem gênero, o texto é idêntico ao de hoje | PASS | `SheetWriterGenreTests.cs`; CI 53077593601 do PR 64 |
| IT-01 | A saída termina em "Sem gênero: 1." e o banco tem os gêneros certos; a mesma planilha com seis colunas não muda nenhum; com sete e a célula de "Evidências" vazia, só… | PASS | `ExternalGenreTests.cs`, `ImportGenreTests.cs`; CI 53077593601 do PR 64 |
| IT-02 | Todas as músicas ficam com Rock; o número de chamadas ao YouTube é o mesmo de sem a opção; com `--genre roque` e com `--genre ""`, sai o erro, com código 1 e nenhuma… | PASS | `SheetGenreTests.cs`; CI 53077593601 do PR 64 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — nenhuma chamada a mais ao YouTube com `--genre` (IT-02); planilha de seis colunas e a saída de hoje iguais (UT-02, UT-03); migration compatível com a versão anterior (guarda de migrations)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há servidor no ar: ele depende da pessoa (SPEC-0006, G6); integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — `docs/piloto.md` explica o `--genre`; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — O exemplo de `--genre` no `docs/operations.md` entra no PR de versão do épico, para não cruzar com a SPEC-0006, que espera o servidor.

### Deploy
N/A — não há servidor no ar: ele depende da pessoa (SPEC-0006, G6). Integrada à `main` pelo PR 64, com merge commit.

### Pendências
O exemplo de `--genre` no `docs/operations.md` entra no PR de versão do épico, para não cruzar com a SPEC-0006, que espera o servidor.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0056`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
