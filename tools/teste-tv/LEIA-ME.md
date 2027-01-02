# Teste do YouTube na TV do bar

Este teste responde se os vídeos do YouTube tocam bem na TV do bar: com som, sem propaganda e sem travar.
São 15 minutos de preparo e 1 hora de teste. Você não precisa saber programar: siga um passo por vez, na ordem.

- **A senha da conta só se digita no site do YouTube.** Nunca a escreva em conversa, em arquivo ou no documento de respostas.
- **Os registros que a página baixa não entram no repositório** (a pasta do projeto que vai para a internet).
- Se a tela não mostrar o que o passo diz, veja [Quando algo dá errado](#quando-algo-dá-errado).

## Palavras que aparecem aqui

- **Terminal:** a janela de texto onde se cola um comando e se aperta Enter. No Windows, ela se chama Prompt de Comando.
- **Servidor:** um programa pequeno que entrega a página de teste ao Chrome. Ele só funciona dentro deste computador.
- **Perfil:** uma pasta com o login e as configurações do Chrome. O teste usa dois perfis só dele e não mexe no seu.
- **Rodada:** uma parte do teste. São três: controle (sem conta), premium (com a conta) e contínua (como num dia de bar).
- **Placar:** os números na coluna da direita da página de teste.
- **Registro:** o arquivo de texto que a página baixa quando você aperta a tecla E.

## 1. Separar (antes do dia)

1. Separe o computador que vai ficar ligado na TV, com Windows ou Linux.
2. Abra o Google Chrome nele. Chromium, Edge e janela anônima não servem.
3. No Chrome, clique nos três pontinhos, em "Ajuda" e em "Sobre o Google Chrome". Deve aparecer que ele está atualizado.
4. Anote o número da versão que aparece ali. Ele vai para o documento de respostas.
5. Instale o Python 3, o programa que faz o papel de servidor. No Windows, abra a Microsoft Store e instale o "Python Install Manager" ou o "Python 3.x". No Linux, ele quase sempre já vem instalado.
6. Separe uma conta Google usada só na TV, com o YouTube Premium completo. O Premium Lite não serve: ele mostra propaganda.
7. Copie a pasta `tools/teste-tv` para a Área de Trabalho do computador da TV, ou use-a direto no pendrive. Não a copie para a pasta pessoal (a que tem o seu nome de usuário): ali o teste cria outra pasta chamada `teste-tv`, que guarda o login da conta.
8. Abra a pasta copiada. Devem aparecer os arquivos `LEIA-ME.md` e `teste-tv.html`.

## 2. Como abrir o terminal na pasta certa

**No Windows**

1. Abra a pasta `teste-tv` que você copiou.
2. Clique na barra de endereço, no alto da janela, onde está o caminho da pasta. O texto fica selecionado.
3. Digite `cmd` e aperte Enter. Abre uma janela preta, o Prompt de Comando. Não use o PowerShell.
4. Digite `dir` e aperte Enter. O nome `teste-tv.html` deve aparecer na lista.
5. Digite `python --version` e aperte Enter. Deve aparecer "Python 3" e mais números.

**No Linux**

1. Abra a pasta `teste-tv` que você copiou.
2. Clique com o botão direito num espaço vazio da pasta e escolha "Abrir no terminal". Abre uma janela de texto.
3. Digite `ls` e aperte Enter. O nome `teste-tv.html` deve aparecer.
4. Digite `python3 --version` e aperte Enter. Deve aparecer "Python 3" e mais números.

**Para usar um comando**

1. Copie a linha inteira do comando, daqui de baixo. É uma linha só, mesmo que a tela a mostre quebrada.
2. Cole no terminal: Ctrl+V no Windows, Ctrl+Shift+V no Linux.
3. Aperte Enter.

## 3. Os cinco comandos

Use só a lista do seu sistema. Os passos do teste dizem a hora de cada comando.

### Linux

Comando 1, abre o servidor:

```bash
python3 -m http.server 8080 --bind 127.0.0.1
```

Comando 2, rodada controle:

```bash
google-chrome --user-data-dir="$HOME/teste-tv/perfil-controle" "http://localhost:8080/teste-tv.html?rodada=controle&seg=45"
```

Comando 3, abre o YouTube no perfil Premium:

```bash
google-chrome --user-data-dir="$HOME/teste-tv/perfil-premium" https://www.youtube.com
```

Comando 4, rodada premium:

```bash
google-chrome --user-data-dir="$HOME/teste-tv/perfil-premium" "http://localhost:8080/teste-tv.html?rodada=premium&seg=45"
```

Comando 5, rodada contínua:

```bash
google-chrome --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble --user-data-dir="$HOME/teste-tv/perfil-premium" "http://localhost:8080/teste-tv.html?rodada=continua&seg=0&auto=1&voltas=3&lista=5NNi4JIwsCo,tfhwXKd1W_o,9Lxm0iSnKNc,hFCjGiawJi4,hzScwAhJY7s,8Qqof-Re98s,fJ9rUzIMcZQ"
```

### Windows (Prompt de Comando)

Comando 1, abre o servidor:

```bat
python -m http.server 8080 --bind 127.0.0.1
```

Comando 2, rodada controle:

```bat
"C:\Program Files\Google\Chrome\Application\chrome.exe" --user-data-dir="%USERPROFILE%\teste-tv\perfil-controle" "http://localhost:8080/teste-tv.html?rodada=controle&seg=45"
```

Comando 3, abre o YouTube no perfil Premium:

```bat
"C:\Program Files\Google\Chrome\Application\chrome.exe" --user-data-dir="%USERPROFILE%\teste-tv\perfil-premium" https://www.youtube.com
```

Comando 4, rodada premium:

```bat
"C:\Program Files\Google\Chrome\Application\chrome.exe" --user-data-dir="%USERPROFILE%\teste-tv\perfil-premium" "http://localhost:8080/teste-tv.html?rodada=premium&seg=45"
```

Comando 5, rodada contínua:

```bat
"C:\Program Files\Google\Chrome\Application\chrome.exe" --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble --user-data-dir="%USERPROFILE%\teste-tv\perfil-premium" "http://localhost:8080/teste-tv.html?rodada=continua&seg=0&auto=1&voltas=3&lista=5NNi4JIwsCo,tfhwXKd1W_o,9Lxm0iSnKNc,hFCjGiawJi4,hzScwAhJY7s,8Qqof-Re98s,fJ9rUzIMcZQ"
```

## 4. Preparar (15 minutos)

1. Nas configurações de energia do computador, escolha "Nunca" para apagar a tela e para suspender (dormir).
2. Ligue o computador na TV com o cabo HDMI. A imagem do computador deve aparecer na TV.
3. Nas configurações de tela, escolha a resolução 1920×1080. A imagem deve ocupar a TV inteira.
4. Nas configurações de som, escolha a TV ou o som do bar como saída. O som de teste do computador deve sair ali.
5. Abra o terminal na pasta `teste-tv` e use o **comando 1**. Deve aparecer uma linha que começa com "Serving HTTP". Não abra o endereço que aparece nela.
6. Deixe essa janela aberta até o fim da rodada premium: ela é o servidor. É normal aparecerem linhas novas nela.
7. Abra um segundo terminal na mesma pasta. Os comandos 2 a 5 são sempre nele. No Linux, ele só aceita outro comando depois que você fecha o Chrome.
8. No segundo terminal, use o **comando 3**. O Chrome abre no site do YouTube. Se ele perguntar se quer ser o navegador padrão, pode recusar.
9. Clique em "Fazer login" e entre na conta da TV. A foto ou a letra da conta deve aparecer no canto de cima.
10. Olhe o logotipo no canto de cima, à esquerda. Deve estar escrito "Premium" ao lado do símbolo do YouTube.
11. No mesmo Chrome, clique nos três pontinhos e em "Configurações". Depois, em "Privacidade e segurança" e em "Cookies de terceiros". Cookies são o que leva o seu login até o vídeo.
12. Na parte dos sites com permissão, clique em "Adicionar", escreva `[*.]youtube.com` e confirme. O endereço deve aparecer na lista.
13. Feche todas as janelas do Chrome. A janela do servidor continua aberta.

## 5. Rodada controle (10 minutos, sem conta)

Esta rodada mostra como o YouTube se comporta sem a conta Premium. Aqui, propaganda é esperada.

1. No segundo terminal, use o **comando 2**. Deve abrir a página de teste: o vídeo à esquerda, o placar à direita.
2. Clique em "Iniciar (clique uma vez)". O primeiro vídeo começa. A página troca de vídeo sozinha, a cada 45 segundos.
3. Fique olhando a tela e aperte uma tecla quando acontecer:
   - **A** a cada propaganda que aparecer;
   - **S** se o vídeo tocar sem som;
   - **T** se o vídeo travar e o número de travadas no placar não aumentar.
4. Espere aparecer "Rodada completa. Aperte E para baixar o registro."
5. Aperte **E**. O arquivo `log-controle.txt` deve aparecer na pasta Downloads.
6. Anote os números do placar.
7. Feche todas as janelas do Chrome.

Nenhuma propaganda nesta rodada não estraga o teste. Siga em frente.

## 6. Rodada premium (10 minutos, com a conta)

1. No segundo terminal, use o **comando 4**. Deve abrir a mesma página de teste. **Não clique em Iniciar ainda.**
2. Aperte **F12**. Abre um painel com ferramentas do Chrome.
3. Nesse painel, clique na aba "Rede" (ou "Network"). A lista começa vazia ou quase vazia.
4. Agora clique em "Iniciar (clique uma vez)". O primeiro vídeo começa e a lista do painel se enche.
5. Com o primeiro vídeo tocando, escreva `player` no campo de filtro do painel. A lista fica menor.
6. Clique nas linhas chamadas `player` até achar a que tem `youtubei/v1/player` no endereço.
7. Clique na aba "Resposta" (ou "Response") dessa linha. Aparece um texto comprido.
8. Clique nesse texto, aperte Ctrl+F e procure `logged_in`. Logo depois dele há um número: 1 quer dizer que a conta chegou ao vídeo; 0, que não chegou.
9. Clique na coluna da direita da página de teste, fora do painel.
10. Aperte **1** ou **0**, o número que estiver lá. Ele deve aparecer no placar, em "login no player (logged_in)".
11. Aperte F12 para fechar o painel.
12. Continue olhando a tela e use as teclas **A**, **S** e **T** como na rodada controle. Aqui não deve aparecer propaganda.
13. Repare na troca de um vídeo para o outro. Não deve aparecer propaganda, aviso nem tela de sugestões.
14. Espere aparecer "Rodada completa. Aperte E para baixar o registro."
15. Aperte **E**. O arquivo `log-premium.txt` deve aparecer na pasta Downloads.
16. Anote os números do placar. Devem ter tocado 12 de 13: um dos vídeos não toca, e isso é de propósito.
17. Feche todas as janelas do Chrome.

O vídeo que não toca é o `9Lxm0iSnKNc`. O dono dele não deixa tocar fora do YouTube, e a página precisa pulá-lo sozinha, em até 5 segundos.

## 7. Rodada contínua (40 minutos, como num dia de bar)

1. Reinicie o computador. Não abra o Chrome.
2. Abra o terminal na pasta `teste-tv` e use o **comando 1** de novo. Deve aparecer a linha que começa com "Serving HTTP".
3. Abra o segundo terminal na mesma pasta e deixe um relógio com segundos à mão.
4. Use o **comando 5** e conte os segundos até sair som na TV. A página abre em tela cheia. **Não clique em nada.**
5. Anote quantos segundos levou. O som deve sair em até 15 segundos.
6. Deixe tocar por 40 minutos, sem mexer no computador. A tela não deve apagar.
7. Olhe de vez em quando e anote propaganda, vídeo travado ou aviso entre duas músicas.
8. Depois de 40 minutos, clique na coluna da direita e aperte **A** uma vez para cada propaganda que você anotou.
9. Anote os números do placar.
10. Aperte **E**. O arquivo `log-continua.txt` vai para a pasta Downloads, talvez sem aviso na tela.
11. Aperte **Alt+F4**. A tela cheia fecha.
12. Confira se os três registros estão na pasta Downloads.
13. Na janela do servidor, aperte Ctrl+C. O servidor para, e a janela pode ser fechada.

## 8. Responder (5 minutos)

1. Abra o documento [docs/piloto/teste-da-tv.md](../../docs/piloto/teste-da-tv.md). Ele fica na pasta do projeto, não no pendrive.
2. Preencha as quatro linhas do começo, depois dos dois-pontos.
3. Em cada `Resposta:`, escreva só `sim` ou `não`, em letras minúsculas.
4. Em cada linha "Medida", escreva o que você anotou. A tabela de baixo diz onde achar cada número.
5. Na última linha do documento, escreva só uma das duas frases: `Seguir com o YouTube` ou `Parar e rever o ADR-0024`. O ADR-0024 é o documento em que o projeto escolheu o YouTube.
6. Não escreva mais nada depois dessa frase. Comentários vão em "Observações".
7. Entregue todos os registros baixados a quem cuida do projeto. Não os coloque na pasta do projeto.
8. Quando não houver mais rodada para repetir, feche o Chrome e abra a sua **pasta pessoal** (a que tem o seu nome de usuário). A pasta `teste-tv` que está ali guarda o login da conta: dentro dela aparecem `perfil-controle` e `perfil-premium`.
9. Selecione essa pasta `teste-tv` e aperte Shift+Delete, para ela não ficar na lixeira. A outra `teste-tv`, da Área de Trabalho ou do pendrive, só tem a página e este roteiro: não guarda login e pode ficar.

Se preferir, conte as respostas ao agente, e ele preenche o documento. O que você não responder fica vazio.
"Seguir com o YouTube" só vale se as seis respostas aprovarem. "Parar e rever o ADR-0024" vale com qualquer resposta.

| Pergunta | Aprova com | Onde achar a medida |
|---|---|---|
| 1. Toca com som sozinho? | sim | os segundos que você contou na rodada contínua |
| 2. Apareceu propaganda com a conta Premium? | não | "anúncios vistos", no placar de cada rodada |
| 3. A conta chegou ao player? | sim | "login no player (logged_in)", no placar da premium |
| 4. Algum vídeo que devia tocar foi recusado? | não | "tocaram" e "erros", no placar da premium |
| 5. A troca de música é limpa? | sim | "início lento (suspeita)", no placar da premium e da contínua |
| 6. Tocou 1 h sem travar? | sim | "travadas", no placar da contínua; a maior é o maior número de segundos nas linhas `destravou` do registro `log-continua.txt`. Para responder "sim", a tela também não pode ter apagado em nenhuma das três rodadas |

**Se uma resposta reprovou:** corrija a causa pela tabela de baixo e repita só aquela rodada, uma vez. Se o servidor estiver fechado, use o comando 1 antes. Vale o segundo resultado. Na medida, escreva os dois.

Antes de repetir, anote os números do placar: ele recomeça do zero. O registro novo sai com um número no nome, como `log-premium (1).txt`. Vale o arquivo com o número maior.

## Quando algo dá errado

| O que aparece | O que fazer |
|---|---|
| erro 153, ou "O player não respondeu em 15 s." | abra a página pelo comando, nunca com dois cliques no arquivo |
| aviso vermelho de página aberta por IP (um endereço feito de números) | troque o número por `localhost`; por número, o YouTube recusa quase todo vídeo |
| propaganda na rodada premium ou contínua, ou `logged_in` igual a 0 | confira a conta, o plano e a permissão de cookies (parte 4, passos 8 a 13) e repita a rodada |
| a rodada contínua pede um clique | havia janela do Chrome aberta: feche todas e use o comando 5 de novo |
| um vídeo da rodada contínua saiu do ar | no comando 5, troque o código dele em `lista=` pelo código de outro vídeo (o que vem depois de `v=` no endereço dele no YouTube) e repita a rodada |
| um vídeo da rodada premium saiu do ar (não vale para o `9Lxm0iSnKNc`) | siga os passos de [Vídeo fora do ar na rodada premium](#vídeo-fora-do-ar-na-rodada-premium) |
| no Windows, um aviso de que o sistema não encontrou o caminho do Chrome | ele pode estar em outra pasta: nos comandos 2 a 5, troque o começo, `"C:\Program Files\Google\Chrome\Application\chrome.exe"`, por `"%LOCALAPPDATA%\Google\Chrome\Application\chrome.exe"`, com as aspas |
| a tecla não conta no placar | clique na coluna da direita da página e aperte de novo |

### Vídeo fora do ar na rodada premium

Aqui você testa só um vídeo substituto, que conta no lugar do que saiu do ar.

1. Espere a rodada terminar e aperte **E** para baixar o registro.
2. Anote os números do placar. Ele recomeça do zero no passo 5.
3. Escolha outro vídeo no YouTube e copie o código dele: o que vem depois de `v=` no endereço.
4. Na página de teste, clique na barra de endereço do Chrome e aperte a tecla **End**. O cursor vai para o fim do endereço. Sem isso, o que você digitar apaga o endereço.
5. Escreva `&lista=` e, sem espaço, o código do vídeo. Aperte Enter. A página abre de novo, com o placar zerado.
6. Clique em "Iniciar (clique uma vez)". Deve tocar só esse vídeo.
7. Espere aparecer "Rodada completa" e aperte **E** de novo. O registro novo sai com um número no nome, como `log-premium (1).txt`. Entregue os dois.

Se o substituto também não tocar, escolha outro e troque o código que já está depois de `&lista=`. Não acrescente um segundo `&lista=`.
