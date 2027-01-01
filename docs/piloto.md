# Juker no bar: guia da noite

Imprima e deixe perto do caixa. Nos exemplos, troque `juker.meubar.com.br` pelo endereço do seu site.

## Abrir a casa
1. Ligue a TV e o computador dela. A página do Juker abre sozinha, pelo atalho.
2. No celular, abra o painel (`juker.meubar.com.br/admin`). Ele precisa mostrar "TV ligada".
3. Confira se sai som. Não saiu? Veja "Sem som".

## Fechar a casa
1. No painel, toque em "Pausar pedidos".
2. Desligue a TV e o computador dela.

Às 06:00 a fila é apagada e o bar volta a aceitar pedidos sozinho.
Cuidado: "Recomeçar a fila", no painel, também apaga todos os pedidos, e na hora.

## Ligar a TV pela primeira vez
1. No Chrome do computador da TV, entre no YouTube com uma conta Google só da TV, com Premium. Nunca use a conta pessoal do dono.
2. Nas configurações do Chrome, em cookies de terceiros, permita o site `[*.]youtube.com`.
3. Abra `https://juker.meubar.com.br/tv`. Use sempre o nome do site, nunca um número de IP.
4. Em "Conectar esta TV", entre com o usuário e a senha do painel. Se o Chrome oferecer para salvar a senha, escolha "Nunca".
5. Feche todas as janelas do Chrome e crie um atalho com esta linha. No Windows:
   ```text
   "C:\Program Files\Google\Chrome\Application\chrome.exe" --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble https://juker.meubar.com.br/tv
   ```
   No Linux:
   ```text
   google-chrome --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble https://juker.meubar.com.br/tv
   ```
6. Ponha o atalho para abrir junto com o computador. No Windows: teclas Windows + R, digite `shell:startup` e copie o atalho para essa pasta.
7. Ajuste o computador para não dormir, entrar sozinho, sem pedir senha, e não reiniciar para atualizar no horário do bar.
8. Reinicie o computador. A música tem que começar sem ninguém tocar em nada.

Regras da TV:
- Uma TV por bar. Para várias telas, use um divisor HDMI.
- A página do Juker fica sempre na frente: nada de abrir outra janela por cima.
- Se clientes alcançam o teclado, não abra o painel nesse computador.

## Sem som
1. Confira o volume da TV e a saída de som dela.
2. Aperte Enter no teclado do computador da TV.
3. Não voltou? Desligue e ligue esse computador.

## Sem internet
A música para, porque o vídeo vem do YouTube, e a TV mostra "Sem conexão com o Juker. Tentando de novo…".
1. Desligue e ligue o roteador. Se não resolver, ligue o computador da TV na internet do celular.
2. Quando a internet voltar, a TV volta sozinha.
3. A internet voltou e a TV mostra uma página de erro do navegador? Desligue e ligue o computador dela.

## Plano B
**caiu tudo: toque no celular do bar a playlist que já está baixada**

Celular: ______________________ Playlist: ______________________

- Antes da primeira noite, baixe essa playlist no YouTube Music desse celular, com a mesma conta Premium da TV.
- Ponha esse celular na internet pelo menos uma vez por mês. Sem isso, a playlist baixada some.

## Músicas novas
Quem cuida do servidor põe a chave do YouTube no `.env` e roda os dois comandos no servidor, em `/srv/apps/juker`, uma vez para cada playlist nova. No lugar de `rock`, vai o nome do bar que aparece no link do cliente, depois de `/b/`. Entre um e outro, confira a planilha `casa.csv`, que fica na pasta pessoal dessa conta.
```text
sudo docker compose exec -T juker dotnet Juker.Host.dll admin youtube-csv --source "<link da playlist>" --kind clipe --house > ~/casa.csv
sudo docker compose exec -T juker dotnet Juker.Host.dll admin import-catalog --file - --venue rock < ~/casa.csv
```
Para dizer o gênero da playlist inteira, escreva `--genre sertanejo` no primeiro comando, depois de `--kind clipe`. Com mais de um, separe por vírgula: `--genre sertanejo,forro`. Se o gênero não existir, o comando mostra a lista dos que existem. O bar que vai mostrar só alguns gêneros precisa disso em toda playlist: nele, música sem gênero não aparece.

`--house` é só para a playlist da casa. Nas outras, tire essa palavra: outra planilha com ela trocaria a playlist da casa inteira.

## Alguém saiu da equipe
Peça na hora, a quem cuida do servidor, uma senha nova para o usuário dessa pessoa. O acesso dela acaba na mesma hora.

## Para quem cuida do servidor
Rode tudo no servidor, em `/srv/apps/juker`. Atualize só com o bar fechado.
- `sudo ./preparar.sh servidor`: pergunta o endereço e o contato, cria o `.env` e põe o site na entrada. Só na primeira vez.
- `sudo ./atualizar.sh juker:AAAAMMDD-HHMMSS`: copia os dados, põe essa versão no ar e volta para a anterior se a nova não funcionar.
- `sudo ./copia.sh`: guarda uma cópia dos dados em `copias/`. Ficam as 14 mais novas.
- `sudo ./restaurar.sh copias/juker-AAAA-MM-DD-HHMM.dump`: troca os dados de agora pelos dessa cópia.
- `sudo docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana`: senha nova para `ana`.
- `sudo docker compose exec -T juker dotnet Juker.Host.dll admin test-alert`: manda uma mensagem de teste para o endereço dos avisos e diz se ela chegou. O endereço fica em `JUKER_ALERTS_URL`, no `.env`: depois de mudá-lo, rode `sudo docker compose up -d` antes do teste.
- `sudo docker compose exec -T juker dotnet Juker.Host.dll admin forget --venue rock --date AAAA-MM-DD --comanda 12`: apaga os pedidos, o bloqueio e as entradas da comanda 12 naquela noite, quando o cliente pede. A data é a do dia em que a noite começou, também para o que aconteceu de madrugada. Nas cópias de segurança, os dados somem em até 30 dias.
- `sudo docker compose up -d`: rode depois de mudar o `.env`. Não exporte essas variáveis no terminal: elas valeriam mais que o arquivo. `sudo docker compose logs juker`: mostra o que o Juker registrou.
- Faltou luz durante uma restauração? O Juker não liga sozinho: rode `sudo docker compose up -d`. Os dados são os de antes ou os da cópia, nunca pela metade. Confira quais e, se precisar, restaure de novo.
- Faltou luz durante uma atualização? Rode o mesmo comando da atualização de novo.
