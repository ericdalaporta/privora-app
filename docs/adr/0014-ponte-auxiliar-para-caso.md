# ADR-0014: ponte local do auxiliar para o caso

- Status: aceita (2026-12-12), Etapa 4 do plano da 0.3.0, depois da revisão do agente `arquitetura`, que recomendou
  aceitar com ajustes; todos foram incorporados abaixo. Altera um ponto da ADR-0013, que tem nota: "a foto e as URLs não
  são gravadas em disco" continua valendo para a foto; os endereços podem ficar num arquivo cifrado e temporário, só a
  pedido.
- Contexto: o auxiliar `Privora.VisionHelper.exe` (ADR-0013) acha endereços com possíveis cópias. Antes desta ADR, a
  pessoa precisava copiá-los à mão para um caso no app. O app não tem rede (ADR-0001) e guarda dados só cifrados
  (ADR-0002). A ponte não pode criar canal de rede nem servidor local, e não pode levar a imagem ao app.
- Alternativas:
  1. área de transferência protegida: some em 120 s, mas outros programas leem a área de transferência, e listas longas
     ficam frágeis;
  2. **arquivo temporário cifrado com DPAPI (usuário atual), retirado ao ler**;
  3. pipe nomeado ou socket local: abre uma superfície de ataque entre processos e exige os dois programas abertos ao
     mesmo tempo. A verificação de rede do build não detecta pipes, então o motivo de recusar é a superfície, não o build;
  4. o auxiliar gravar direto no `privora.dat`: duas escritas concorrentes no arquivo do app, e o auxiliar passaria a
     conhecer o modelo dos casos.
- Decisão: opção 2, implementada em `src/Privora.Core/Bridge.cs` (`ResultBridge`), usada pelos dois lados. O auxiliar já
  referenciava o `Privora.Core.dll`.
  - **Conteúdo.** Versão, data de criação e, por endereço: tipo (página ou arquivo), fonte, URL e título público. O tipo
    `BridgeItem` não tem campo para imagem, nome ou caminho de arquivo, hash, chave ou contato.
  - **Endereços.** Só http/https absolutos, até 2.048 caracteres, sem usuário e senha, sem caracteres de controle ou de
    formatação (bidi, largura zero). Esquema e host vão para minúsculas, e o host internacional aparece em punycode para
    tornar visíveis letras parecidas. Duplicatas saem. Títulos e fontes são limpos e encurtados. Isso é refeito ao ler.
  - **Arquivo.** Cabeçalho `PRB1` mais um blob `ProtectedData` (usuário atual, entropia própria), gravado de forma
    atômica (temporário com nome único) em `%LOCALAPPDATA%\Privora-Local\ponte\resultados.bin`. Limites: 2.000
    endereços e 2 MB.
  - **Leitura.** O app "reivindica" o arquivo: move para um nome único, lê para a memória e sobrescreve. Assim, um lote
    gravado depois nunca é apagado por engano. São recusados:
    - ponto de reanálise (link para outro lugar);
    - arquivo acima de 2 MB, recusado antes de decifrar;
    - arquivo ilegível ou de outra versão;
    - data no futuro (mais de 10 min);
    - mais de 24 horas.
  - **No auxiliar.** O botão "Levar ao Privora…", nas abas da foto e da Multibusca, só grava depois de uma confirmação
    que diz quantos endereços, o que vai, o que não vai e por quanto tempo. O auxiliar apaga sobras e lotes vencidos ao
    abrir.
  - **No app.**
    - O botão "Importar do auxiliar…" fica em Meus casos, e há um aviso na lista quando existe um lote.
    - Na importação, as caixas aparecem **desmarcadas**. Os não marcados são descartados. "Cancelar" devolve o lote sem
      renovar o prazo. "Descartar todos" apaga.
    - Os escolhidos vão para a lista nova `Incident.UncheckedLinks` ("a conferir"), com uma nota na linha do tempo. Não
      entram em `Links`.
    - "a conferir" aparece separada em Detalhes, no relatório e no dossiê, e nunca nos modelos de pedido.
    - "Conferi: abri e vi o conteúdo" pede confirmação e move o endereço para `Links`. Isso preserva a confirmação
      humana da ADR-0008.
    - O app também apaga lotes vencidos ao abrir.
  - **Limpeza.** "Apagar todos os dados" (`SecureStore.WipeAll`) e a desinstalação com apagar dados
    (`Installer.WipeData`) sobrescrevem e removem a pasta `ponte`.
- Consequências:
  - (+) O app continua sem rede: ler um arquivo local não muda as verificações estática e de binários.
  - (+) A imagem nunca chega ao app por esta via, e outra conta do Windows não consegue ler o arquivo.
  - (−) O DPAPI do usuário atual **não** impede outro programa da mesma conta de ler ou forjar um lote: a entropia é uma
    constante na DLL. A defesa é limitar o que um lote pode fazer: só endereços, limpos, que entram desmarcados e como "a
    conferir". É o mesmo limite do `privora.dat`.
  - (−) Por até 24 horas, os endereços ficam em disco, cifrados. Um lote vencido só é apagado quando o app ou o auxiliar
    abre.
  - (−) Se o app instalado e a prévia do auxiliar tiverem versões diferentes do Core, um lote de outra versão é recusado
    e apagado, com aviso.
- Verificação:
  - 17 testes unitários (`tests/Privora.Tests/BridgeTests.cs`):
    - ida e volta, cifra sem texto legível e endereços hostis (javascript:, file:, data:, UNC, credenciais, bidi,
      controle, longos, IDN);
    - limites, expiração, data futura, adulteração, JSON em texto claro, outra entropia e lote forjado pelo mesmo usuário;
    - dois lotes seguidos (reivindicação), devolução sem renovar prazo e descarte;
    - "a conferir" fora dos modelos e separada no relatório e no dossiê;
    - limpeza por `WipeAll` e casos antigos sem a lista.
  - Selftest offline do auxiliar, 22 verificações: itens da foto e da Multibusca, nada gravado sem confirmação, texto da
    confirmação, limpeza ao abrir, botões e nomes acessíveis.
  - E2E com lote sintético: nada marcado por padrão, nome acessível, Cancelar guarda, importados ficam fora dos
    endereços do caso, "Conferi" move.
  - `tests/installer-test.ps1`: a pasta `ponte` é apagada com os dados.
  - Nenhum endereço é gravado em log: só a área e o tipo do erro.
