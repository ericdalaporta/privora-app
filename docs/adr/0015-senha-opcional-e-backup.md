# ADR-0015: Senha opcional, backup cifrado e lembretes de prazo

- Situação: aceita (2026-12-12, Etapa 6)
- Complementa: ADR-0002 (armazenamento com DPAPI)

## Contexto
O arquivo `privora.dat` é cifrado com a proteção de dados do Windows (DPAPI) da conta atual. Isso não protege contra
quem usa a mesma conta, um risco comum em casos de violência doméstica. Além disso, a pessoa não tinha como levar os
casos para outro computador, e os prazos só apareciam se ela abrisse a página Prazos.

## Decisão
- **Senha opcional (formato PRV2).** O DPAPI continua por fora. Por dentro, há um envelope de senha `PWD2`:
  - PBKDF2-HMAC-SHA256 com 600 mil iterações, calculado pela CNG do Windows (`bcrypt.dll`, local; uns 0,5 s), com a
    implementação gerenciada como reserva;
  - uma saída mestra de 32 bytes, dividida por HMAC em uma chave AES-256-CBC e uma chave HMAC-SHA256 (cifra e depois
    autentica, com o MAC verificado em tempo constante antes de decifrar);
  - sal de 16 bytes e IV novo a cada gravação;
  - teto de 2 milhões de iterações no cabeçalho.
- **Não existe recuperação de senha.** "Esqueci a senha" move o arquivo para `privora.dat.senha-esquecida-*`, sem
  apagá-lo.
  - O app abre vazio e avisa a cada abertura enquanto o arquivo guardado existir.
  - Com a senha antiga, os casos são recuperados (só acrescenta casos).
  - "Apagar todos os dados" também apaga esses arquivos.
- **Trocar, remover e criar backup exigem a senha atual.** Depois de 3 erros, o desbloqueio espera alguns segundos;
  o custo do PBKDF2 é a barreira principal.
- **Backup (`.prvbak`, formato `PRVBK1` + `PWD2`).** O arquivo não usa DPAPI, para abrir em outro computador.
  - A senha do backup tem pelo menos 12 caracteres, porque o arquivo pode ser atacado fora do computador.
  - As pastas dos arquivos ficam de fora por padrão: elas podem mostrar o nome de usuário.
  - Ao restaurar:
    - o arquivo tem um limite de 32 MB;
    - caminhos de rede, de dispositivo e com fluxo alternativo são descartados, porque verificar esses arquivos faria o
      Windows conectar-se a outro computador;
    - só se acrescentam casos (por Id): nada é apagado ou sobrescrito.
- **Lembretes.** Ao abrir, uma vez por dia, só depois do desbloqueio, aparecem contagens (vencidos, vencem hoje,
  próximos), sem título de caso nem canal. O lembrete pode ser desligado em Prazos.

## Alternativas consideradas
- **Só DPAPI.** Não protege contra quem usa a mesma conta.
- **Argon2 ou scrypt.** Não fazem parte do .NET Framework nem do Windows; exigiriam um pacote ou um porte próprio de
  código criptográfico.
- **AES-GCM.** Não está disponível na API gerenciada do .NET Framework 4.8.1. A CNG ofereceria, mas com mais código
  nativo; a combinação CBC + HMAC é padrão e testada.
- **Backup cifrado com DPAPI.** Não abriria em outro computador, que é justamente o objetivo do backup.
- **Recuperação por pergunta secreta ou por e-mail.** Enfraquece a proteção ou exige rede e servidor.

## Consequências
- Quem esquecer a senha perde os casos, a menos que tenha um backup. A interface avisa disso antes de ativar a senha.
- A senha não protege enquanto o Privora está aberto, nem contra programas que capturam o teclado. Também não alcança
  cópias antigas do arquivo que o SSD ou cópias de sombra possam manter.
- Em WPF, a senha fica temporariamente em `string` (`PasswordBox.Password`). Não há bloqueio por inatividade.
  Pendências: avaliar `SecurePassword` e bloquear após inatividade.
- O sal e as iterações só mudam ao trocar a senha.
