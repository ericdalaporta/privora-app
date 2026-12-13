# PROGRESSO

## 2026-12-11 — Fases 01 a 07 (v0.1.0)

### Decisões
- Viabilidade: sem API pública de StopNCII/Take It Down/ThreatExchange para apps de vítimas → encaminhamento oficial
  (ADR-0004). Nenhuma integração simulada.
- Stack sem downloads: WPF em código + C# 5 + .NET Framework 4.8.1 do Windows (ADR-0001).
- Dados locais cifrados com DPAPI em `%LOCALAPPDATA%\Privora-Local` (ADR-0002); pasta `Privora` pré-existente intocada.
- Similaridade de imagens: porte próprio do PDQ (BSD) + dHash + SHA-256 (ADR-0003).
- Instalador próprio por usuário, sem administrador, com manifesto e rollback (ADR-0005).
- Testes com runner próprio, UI Automation e script de instalador; só dados sintéticos (ADR-0006).

### Verificações (executadas, com saída real)
- Unitários/integração 31/31; E2E 16/16; instalador 22/22; verificação de rede no fonte e nos binários.
- Detalhes e lacunas em TEST_REPORT.md.

### Pendências
- Git, licença, validação em Windows limpo, assinatura de código, PDQ bit a bit, revisão jurídica (HANDOFF.md).
- BACKLOG P1: senha opcional, backup cifrado, lembretes, miniaturas fora da thread de UI, E2E de evidências.

### Próxima ação
Obter do proprietário a decisão de licença; depois validar o instalador em VM limpa.

## 2026-12-11 — Versionamento
### Decisões
- Git for Windows 2.56.1.2 (GPLv2), edição portátil, autorizado pelo proprietário: extraído em
  `%USERPROFILE%\Tools\PortableGit`, sem alterar PATH nem exigir administrador. Fora de `%LOCALAPPDATA%` porque pastas
  criadas ali por este ambiente ficam privadas a ele.
- Commits sem gravar identidade na configuração (identidade passada só no comando, como nos commits anteriores).

### Verificações
- Download da página oficial de releases no GitHub: 69.576.064 bytes; SHA-256 igual ao publicado
  (61c3b282…f391); assinatura Authenticode válida (Johannes Schindelin, via Microsoft ID Verified).
- `git --version` = 2.56.1.windows.2; commit `76f03a4` com 61 arquivos; árvore limpa após o commit.

### Pendências
- Opcional: configurar `user.name`/`user.email` do repositório; definir remoto apenas com autorização.

### Próxima ação
Decisão de licença pelo proprietário.

## 2026-12-12 — v0.2.0: interface, busca na internet e correções
### Decisões
- Interface com 5 abas e Ctrl+1…5; "Buscar por imagem", "Meus casos" e "Prazos" em destaque; linguagem simples.
- Busca reversa na web por fluxo assistido no navegador, sem API e sem scraping (ADR-0007): não há API oficial
  gratuita que inclua o Google. Busca web separada da busca nas pastas.
- PDQ com variantes diedrais e recortes; regra de pouca informação; níveis de confiança (ADR-0003, atualização).
- Versão 0.2.0. `assets/privora.ico` saiu do versionamento (é gerado pelo build).

### Verificações (executadas, com saída real)
- `build.ps1 -Target all`: 42/42 unitários; nenhuma API de rede no fonte e nos binários; instalador 135.168 bytes,
  SHA-256 0eb38a4f…e3e2.
- E2E 22/22; instalador 26/26 com atualização 0.1.0 → 0.2.0 e dados preservados.
- Revisão visual por capturas com dados sintéticos; revisão independente de privacidade (9 achados corrigidos).
- Varredura do histórico e da árvore: sem segredos, e-mails privados, caminhos pessoais, relatórios de casos ou logs.

### Pendências
- Teste manual de busca real com foto comum própria; Narrador, alto contraste e escala.
- Windows limpo, assinatura, licença (inalterados).

### Próxima ação
Repositório privado no GitHub conforme autorização (ver seção seguinte), depois o teste manual do proprietário.

## 2026-12-12 — GitHub (repositório privado)
### Decisões
- Autorização do proprietário: criar **somente** `<conta do proprietário>/Privora`, **privado**; sem force push, sem tornar
  público, sem alterar licença, sem conceder acesso.
- O ícone gerado pelo build (`assets/privora.ico`) foi retirado também do histórico local com `git filter-branch`,
  antes do primeiro push. Backup completo de antes da limpeza: `.git/privora-backup-antes-limpeza-20261212.bundle`
  (verificado com `git bundle verify`). O conteúdo final não mudou (diff vazio). Novos identificadores:
  `76f03a4` → `37ca7ca`, `eacf8f1` → `482030d`, `25b3a5c` → `e426e19`.
- Autenticação oficial pelo Git Credential Manager do Git portátil, com login feito pelo proprietário no navegador.
  A credencial fica no Gerenciador de Credenciais do Windows, não no repositório.

### Verificações
- Conta logada no GitHub: a do proprietário. Antes de criar, o repositório respondia 404 ao dono e o formulário dizia
  "Privora is available": não havia conteúdo para sobrescrever ou mesclar.
- Criado sem README, .gitignore ou licença, com visibilidade **Private** (conferida no formulário e na página).
- Push sem force: `main -> main` (181 objetos). `git ls-remote` = `e426e19` = HEAD local.
- Antes do push: histórico e árvore sem segredos, e-mails privados, caminhos pessoais, relatórios, logs, configurações
  locais (`.claude/settings.local.json` ignorado) ou binários.

### Pendências
- Nenhum colaborador, Actions, Pages ou integração foi configurado.

### Próxima ação
Teste manual do proprietário (busca real com foto comum própria; Narrador e alto contraste).

## 2026-12-12 — Fase A (em andamento, interrompida por limite de uso)
### Feito
- ADR-0008: imagem íntima com fluxo próprio, somente no computador (pergunta de idade bloqueia menores).
- `src/Privora.Core/Dossier.cs` (novo): dossiê para advogado em HTML (sem imagens nem caminhos completos), cronologia,
  "o que falta", conferência do SHA-256, normas verificadas por tipo de caso; `EvidenceGuide` (guia de provas).
- `Reports.cs`: título "Relatório do caso"; JSON legível (datas ISO, códigos com descrição em português, data de
  arquivo desconhecida sai `null` em vez da data mínima do .NET).
- Verificação: `build.ps1 -Target test` compila; 42/42 unitários passam. **Dossiê e JSON novos ainda sem testes.**

### Próxima ação
1. Testes unitários do dossiê e do JSON novo.
2. Aba "Foto íntima" em SearchPage (idade, prévia borrada, cópias na pasta, "é esta foto?", StopNCII/Google, criar caso).
3. Botão "Dossiê para advogado" em Meus casos (diálogo com nome, contato e objetivos; em modo de teste salva sem diálogo).
4. Página "Como guardar provas" em Mais; ajustar textos que proíbem imagem íntima (Canais de ajuda, introdução, busca).
5. Testes E2E, versão 0.3.0, instalador, docs e commit local.

## 2026-12-12 — Motor visual local, benchmark independente e prova de busca real
### Decisões
- ADR-0009 (motor local com SHA, PDQ, SIFT/RootSIFT, RANSAC e blocos), ADR-0010 (provedores e cotas, orçamento R$ 0) e
  ADR-0011 (ferramenta de rede isolada em `tools/netprobe`, fora de `src/`, do `all` e do instalador).
- Parâmetros do motor congelados antes do teste independente. Divisão dos dados por cena.

### Verificações
- Os binários A (dev) e B (otimizado) dão decisões idênticas nas 1.464 linhas consulta × configuração da divisão dev.
- Dev v1 (preliminar): profundo com 573 TP, 89 FN e 0 FP (revocação de 86,6%). v0.2 (PDQ): 354 TP.
- Teste v2 (uma execução): profundo com 1.055 TP, 47 FN e 0 FP em 1.287 consultas (precisão 100%, revocação 95,7%);
  p95 de 5,0 s por consulta contra 47 referências; pico de 540 MB. Os 93 negativos difíceis deram 93 TN. Baixa textura:
  38/50 acertos, e os 12 FN saíram como `INSUFFICIENT_INFORMATION`.
- Ensaio anterior (somente leitura, 18.376 pares): 561/592 TP e 173 FP no ponto "cópia", contra 503 TP e 31 FP da
  referência.
  - 133 desses FP são pares "irmãos" com a mesma base de conteúdo no `corpus`.
  - 40 vêm de quadros consecutivos reais e da caixa contra a caixa na cena.
  - O caminho só PDQ reproduz a v0.2 com 0 divergências.
- Rede, na ferramenta isolada:
  - Commons: `File:Example.jpg` achado por SHA-1, e o SHA-256 dos bytes da URL retornada confere.
  - Openverse: busca por texto com 8 resultados licenciados; uma versão modificada localmente foi reconhecida como
    `HIGH_CONFIDENCE_COPY`.
  - Cloud Vision: conector desligado, só simulação.
- Build limpo `-Target all`: 58/58 testes unitários, verificações de rede no fonte e nos binários OK. UI 22/22.
  Instalador 22/22.
- Índice PDQ com 1M de hashes: consulta p95 de 1,4 ms e revocação de 100% contra a busca linear (hashes aleatórios).

### Pendências
- O app ainda não usa o modo profundo nem os 7 estados. A Fase A (dossiê e foto íntima) segue pausada.
- Nenhuma busca reversa visual real: falta provedor oficial gratuito sem risco de cobrança.
- WebP, HEIC e AVIF não verificados; Windows limpo e assinatura pendentes.
- Quadros vizinhos de vídeo são declarados cópia (ver KNOWN_LIMITATIONS).

### Próxima ação
Decidir com o proprietário se o modo profundo entra na busca do app (aba "Buscar por imagem", com os estados e a
evidência), retomando a Fase A.

## 2026-12-12 — Motor profundo na aba "Buscar por imagem"
### Decisões
- O motor profundo entra só na busca com foto de referência ("Nas minhas pastas" → "Análise detalhada", ligada por
  padrão). A busca por grupos continua com PDQ, porque comparar todos os pares com SIFT seria lento demais.
- Imagens sem informação suficiente aparecem separadas ("não dá para decidir"), nunca como "não é cópia".
- A ordem na tela (estado, número de alterações, distância PDQ) é só da interface. As decisões do motor não mudaram.
- Textos em linguagem simples ficam no núcleo (`VerdictText`), para poderem ser testados.

### Verificações
- `ReferenceSearch` e `VerdictText` com 5 testes unitários novos (63/63 no total). Cobrem cópias e evidência, a imagem
  lisa como indecisa, a referência lisa, o cancelamento, a referência ilegível, a ordem e a vírgula decimal.
- E2E novo: recomprimida e recorte girado 20° achados (o recorte pede conferência), imagem lisa separada, aviso de
  limites. UI 23/23.
- Conferência visual com captura em modo de teste, usando 9 imagens sintéticas do conjunto v2:
  - 5 variantes achadas;
  - o quadro seguinte (negativo difícil) não aparece;
  - "Por que o Privora acha isso" legível.
- Build limpo `-Target all` OK. Instalador 22/22. Nenhuma API de rede no fonte nem nos binários.

### Pendências
- Narrador e alto contraste continuam sem teste manual. A nova versão não foi empacotada como 0.3.0.
- A Fase A (dossiê e fluxo de foto íntima) segue pausada.

### Próxima ação
Teste manual do proprietário com uma pasta própria de fotos comuns, e depois retomar a Fase A.

## 2026-12-12 — Precisão do motor (modo rigoroso opcional), TinEye em sandbox e busca visual em catálogo limitado
### Decisões
- Concordância de blocos de 0,70 como **modo rigoroso opcional**; o padrão continua 0,50 (ADR-0012).
  - Escolhido nos 18.376 pares antigos (559 acertos e 38 FP; meta de 31 FP não alcançada).
  - Passou na regra pré-registrada das cenas inéditas v3.
  - Na regressão do v2 perdeu todas as cópias com tarja de 35% (31/35 → 0/35). Tarja e objeto novo sobre o mesmo
    fundo são a mesma operação em pixels, então o limiar não separa os dois casos.
- Status do Cloud Vision corrigido para "só simulação": não havia código de requisição.
- Nenhuma API oficial de busca reversa visual é gratuita e sem risco de cobrança
  (`docs/engine/RESEARCH_REVERSE_SEARCH_APIS.md`).
  - A TinEye tem sandbox oficial com resultados fictícios. O adaptador foi feito e testado nele; a produção fica
    bloqueada.
- Prova sem chave: busca visual em catálogo limitado em `tools/netprobe`, com aquisição separada da consulta e consulta
  sem rede.
- Revisão visual humana obrigatória no catálogo: o filtro por palavras deixou passar 2 fotos com pessoas, que foram
  excluídas.

### Verificações
- Unidades por par e por consulta reconciliadas. Direção da comparação igual no app e no benchmark.
- Cenas inéditas v3: 330/330 acertos e 0 FP em alta confiança nos dois modos; na faixa de revisão, 60 FP no padrão e
  58 no rigoroso (fundo repetido e quadro vizinho); logotipo compartilhado sem FP.
- Teste v2 com 0,70: 1.022/1.102 (eram 1.055), 0 FP.
- TinEye sandbox: busca por URL e por upload sintético respondidas com o mesmo conjunto fictício. Produção recusa sem
  credencial.
- Catálogo: 64 imagens licenciadas adquiridas (80 requisições, 0 falhas), 2 excluídas, 124 consultas sem rede:
  91/94 no 1º lugar; falsos alertas em 30 ausentes: 1 no padrão (outra tomada do mesmo bule, na revisão) e 0 no
  rigoroso.
- Build limpo `-Target all` OK, sem API de rede no fonte nem nos binários; a ferramenta de rede fica fora do `all` e do
  pacote do instalador.
- Unitários 64/64, UI 23/23 (inclui a busca com análise detalhada em pasta temporária) e instalador 22/22.
- Binário final reproduz 561/173 nos pares antigos: o padrão do app não mudou nenhuma decisão.
- Instalador anterior preservado em `dist\anterior-6f0168a\` (SHA-256 `4974a5bd…8efc`); o novo
  `dist\Privora-Setup-0.2.0.exe` tem SHA-256 `907ec626…1fbe`. A versão não mudou.

### Pendências
- Busca reversa visual na internet depende de decisão do proprietário (conta paga TinEye ou faturamento Google).
- Quadros vizinhos quase idênticos continuam como alta confiança pelo PDQ.
- Narrador e alto contraste sem teste manual; a Fase A segue pausada.

### Próxima ação
Decisão do proprietário sobre a conta paga de busca reversa; sem ela, seguir com a Fase A.

## 2026-12-12 — MVP de busca reversa: adaptador real do Cloud Vision (etapas 2 e 3 aprovadas)
### Decisões
- Novo escopo: busca reversa online, inclusive de foto íntima própria de adulto. Único candidato oficial a R$ 0:
  Cloud Vision Web Detection pelo teste gratuito do Google Cloud (sem cobrança sem upgrade). Yandex sem teste para novos
  clientes; TinEye pago; Bing aposentado; revendedores do Lens excluídos (pesquisa em RESEARCH_REVERSE_SEARCH_APIS.md).
- Adaptador real só em `tools/netprobe` (adendo da ADR-0011). App, núcleo e instalador continuam sem rede.
- **Bloqueio pendente do proprietário:** levar rede e envio de foto íntima ao app exige rever ADR-0001, ADR-0008 e a
  regra do CLAUDE.md sobre envio a terceiros. Decisão só depois da prova com controle íntimo já publicado.

### Verificações
- `vision-selftest`: vermelho com stubs (25 falhas), depois 34/34. Contrato simulado: não é evidência de busca real.
- `vision` sem `--send`: não envia (código 4). Com `--send` e sem credencial: bloqueado, nada enviado (código 4).
- `tineye-sandbox` após mudar `Http.cs`: contrato confirmado de novo.
- `build.ps1 -Target all`: 67/67 unitários; nenhuma API de rede em `src/` nem nos binários. UI e instalador não rodados
  (sem mudança em `src/`). O instalador em `dist/` foi recompilado e inclui trabalho não commitado de outra etapa
  (`Protection.cs`, `Model.cs`), que não foi alterado aqui.
- **Nenhuma busca real feita**: falta a credencial.

### Próxima ação
Proprietário cria o teste gratuito, ativa a Vision API e grava `Privora/GoogleVision`; depois rodar
`tools\netprobe\vision-proof.ps1 -Out docs\engine\results\vision-real -Send` e conferir as URLs.
## 2026-12-12 — Prova real sem cadastro: cópia exata no Wikimedia Commons por SHA-1; revisão do Vision
### Decisões
- Via complementar sem conta: `list=allimages&aisha1=` da API do Commons. Entrada da consulta = só os bytes do
  arquivo; nomes ficam só na aquisição, e o gabarito em pasta separada. Respeita `maxlag`, pausas e 429.
- Limitação: um índice só (Commons), só cópias byte a byte. Não é busca visual, não cobre a internet e não diz nada
  sobre nudez (imagem íntima não deve estar no Commons, e consultar o hash a revelaria).

### Verificações
- Contrato simulado: Commons 24/24, Vision 41/41, ambos vistos falhando antes.
- 1ª execução real: interrompida por HTTP 429 do `upload.wikimedia.org`; achados 2 defeitos meus (pasta vazia aceita,
  gabarito ausente sem tratamento), corrigidos com teste.
- 2ª execução: 1 FP por erro do gabarito: a "miniatura" de `Example.jpg` (mais estreita que 640 px) é o próprio
  original. Agora o rótulo vem dos bytes e a miniatura só é feita de originais mais largos; teste de regressão.
- Execução final (`docs/engine/results/commons-sha1`): 4 TP, 4 TN, 0 FP, 0 FN, 16 requisições.
  - Páginas verificadas (HTTP 200): `File:Example.jpg`, `File:Tsunami_by_hokusai_19th_century.jpg`,
    `File:Felis_catus-cat_on_snow.jpg`, `File:Sunflower_from_Silesia2.jpg` (em commons.wikimedia.org/wiki/).
  - Bytes baixados de novo com SHA-256 igual: 2 de 4. Os outros 2 receberam 429 na nova descarga (rotulados
    "não(HTTP 429)" nessa execução; o rótulo agora é "não conferido").
  - Recomprimidas (2), miniatura (1) e negativo sintético (1): 0 resultados.
- Caminho temporário com nome de usuário removido do relatório de aquisição; o código agora mostra só o nome da pasta.
- Só `-Target netprobe` foi compilado: o instalador em `dist/` não foi tocado.

### Próxima ação
Menor bloqueio restante: a credencial `Privora/GoogleVision` (teste gratuito do Google Cloud, criado pelo proprietário)
para a primeira busca visual real com `vision-proof.ps1 -Send`.
## 2026-12-12 — globalusage (só contrato), trava de contato da Wikimedia e pré-teste do Vision
### Decisões
- A política de User-Agent da Wikimedia exige contato do operador. Não há contato que possa ser usado sem expor dados
  do proprietário ou inventar um. Por isso o globalusage ficou **só em teste de contrato**, sem consulta real.
- As execuções anteriores no Commons (`commons`, `commons-sha1-*`, `catalog-acquire`) usaram User-Agent sem contato.
  Agora qualquer host Wikimedia é recusado antes da rede sem `PRIVORA_NETPROBE_CONTACT`.
- Distinções no código e na saída:
  - página Wikimedia que incorpora o arquivo do Commons (uso incorporado; artigo ou outra página);
  - arquivo (URL do Commons, vindo da etapa SHA-1);
  - republicação independente: **não coberta** pelo globalusage.
- Cobertura do globalusage: só projetos Wikimedia e só o mesmo arquivo. Não é busca na internet, não é busca visual e
  não diz nada sobre imagem íntima.

### Verificações
- Contrato simulado: globalusage 31/31 e Vision 48/48 (falharam antes, 23 e 4), Commons SHA-1 24/24.
- Evidência `docs/engine/results/pre-teste-sem-contato-e-sem-chave/execucao.txt`; todos os casos param com código 6
  antes da rede, sem dizer "0 resultados":
  - `commons-globalusage` e `commons`: bloqueados pela política;
  - `vision-precheck` com 3 controles públicos + negativo: 4 pedidos aceitos, 0 requisições, bloqueado sem credencial;
  - `vision-proof.ps1 -Send`: parou no pré-teste. Sem controles e sem contato: parou sem baixar.
- `build.ps1 -Target test`: 67/67. Instalador em `dist/` intocado. App sem mudança.

### Próximo bloqueio
Dois, ambos do proprietário, e qualquer um destrava uma prova real nova:
1. **Busca visual na web:** criar a credencial `Privora/GoogleVision` (teste gratuito do Google Cloud) e rodar
   `vision-proof.ps1 -Send`.
2. **Globalusage e novas consultas ao Commons:** definir `PRIVORA_NETPROBE_CONTACT` com um contato que o proprietário
   aceite expor à Wikimedia (e-mail, URL ou usuário wiki).

## 2026-12-12 — Prova do Vision independente do contato da Wikimedia (retomada após queda de energia)
### Decisões
- Os 8 controles da prova SHA-1 continuavam íntegros na pasta de testes da sessão: SHA-1 igual ao de
  `commons-sha1/resultados.tsv`. Foram reaproveitados, por isso **não** foi implementada outra fonte fora da Wikimedia.
- Manifesto versionado `tools/netprobe/controles-vision.tsv`: id, SHA-1, tipo, origem e texto esperado na URL.
  Controles: 4 originais do Commons, 2 recompressões locais, 1 miniatura do Commons e 1 negativo sintético.
- `vision-controls` copia os controles para `out/controles-publicos` (ignorado pelo git).
- `vision-batch` roda tudo num processo, nesta ordem: integridade → montagem dos pedidos → simulação ou bloqueio sem
  chave → uma consulta por controle.
  - Saída: `resultados.tsv` com VP/FN/VN/FP-revisar e `urls.tsv` com `pagina` separada de `arquivo`.
  - "NAO_PESQUISADO" (cota, chave, falha de rede) nunca vira "SEM_CORRESPONDENCIAS".
  - Cota esgotada ou chave/faturamento indisponível interrompe o lote.
- `vision-proof.ps1` agora só chama esses comandos e não usa mais a rede da Wikimedia.

### Verificações
- Contrato do lote: 35/35 (antes 8 falhas, depois 1 da regra do negativo sintético). Vision 48/48, SHA-1 24/24,
  globalusage 31/31. `build.ps1 -Target test`: 67/67.
- Evidência em `docs/engine/results/vision-lote-offline/`, toda com os controles reais e 0 requisições:
  - cópia: 8/8 com SHA-1 conferido;
  - simulação: código 4, 8 pedidos montados;
  - `-Send` sem credencial: código 6;
  - controle com 1 bit alterado: código 1, nada enviado.
- Credencial `Privora/GoogleVision` conferida só pela existência (`cmdkey /list`), sem ler o valor: ausente.
- Nenhuma consulta real ao Vision foi feita. Instalador em `dist/` intocado. App e Fase A sem mudança.

### Pendências
- Cada controle é um retrato público conhecido. Isso não diz nada sobre cobertura de imagem íntima.
- O texto esperado ("hokusai", "Example.jpg") é um critério frouxo: pode casar com outras cópias da obra.
- Arquivos acima de cerca de 7,5 MB passam no limite local de 10 MB, mas em base64 podem passar do limite de pedido JSON
  do Vision. Os controles atuais geram no máximo 3,7 MB.
- Se `out/controles-publicos` se perder, readquirir pelo Commons exige `PRIVORA_NETPROBE_CONTACT`.

### Próximo bloqueio
Só a credencial `Privora/GoogleVision`, criada pelo proprietário. Depois, rodar
`powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\netprobe\vision-proof.ps1 -Out .\docs\engine\results\vision-real -Send`.
## 2026-12-12 — Auxiliar "Buscar na internet" (Google Cloud Vision), prévia portátil
### Decisões (ADR-0013, autorizada pelo proprietário)
- `Privora.exe` ganhou o botão "Buscar na internet", que só abre `Privora.VisionHelper.exe` (`Process.Start`); o código de
  `src/` continua sem API de rede.
- O auxiliar é WinForms, fica em `tools/vision-helper/` e referencia o `Privora.NetProbe.exe` (`InternalsVisibleTo`).
  Abas: Configuração, Testar controles públicos e Buscar foto própria.
- A chave é gravada por `CredWriteW` como credencial genérica `Privora/GoogleVision` em UTF-16; a tela mostra só se ela
  existe.
- A foto própria só é enviada com arquivo escolhido + autorização marcada + diálogo de confirmação (padrão "Não").
  Nada é gravado e nada de casos é enviado.
- O resultado separa página de arquivo; só http/https é clicável. "Não foi possível pesquisar" (sem chave, cota, chave
  inválida, rede, limite local, erro do Google) é distinto de "nenhuma correspondência".
- `build.ps1 -Target vision` compila em `out/vision-bin` e monta `out/preview-vision`, fora de `all` e do instalador.
  Motivo: o `out/bin` estava em uso por um Privora aberto.

### Verificações (todas offline)
- Auxiliar: 40/40 (antes 15 falhas). A gravação UTF-16 foi testada com um alvo sintético, depois removido; a chave real
  não foi lida nem gravada.
- UI: 24/24, com o novo passo do botão (falhou antes de existir). Unitários: 67/67.
- NetProbe: Vision 51/51 (inclui o VisionBudget pendente), lote 35/35, SHA-1 24/24, globalusage 31/31.
- Verificação estática e de binários: sem API de rede em `src/`, `Privora.exe` e `Privora.Core.dll`.
- Nenhuma chamada online. Instalador intocado. Fase A, VisionBudget e as mudanças pendentes de Http e VisionSelfTest
  foram preservadas.

### Próximo passo
O proprietário salva a chave na aba Configuração e usa "Testar controles públicos". A foto íntima própria só depois disso, por
decisão dele.
## 2026-12-12 — Revisão do auxiliar após o lote real (out/vision-ready)
- Lote real (17:37:10, controles públicos): 8/8 como esperado (7 VP, negativo VN). O parsing está correto: página e
  arquivo separados, semelhantes e `x-raw-image` descartados.
- Travamento confirmado: a tela ficava em "Pesquisando…" porque criava um `LinkLabel` por endereço (705) na thread da
  janela. Corrigido com lista virtual (`ListView` em modo virtual); teste offline com os TSV reais copiados para
  `tools/vision-helper/fixtures`: 705 links em menos de 1,5 s.
- Atualizações e perguntas vindas da thread de trabalho viraram no-op se a janela já fechou (antes, exceção). Handler
  global de erro inesperado.
- Mensagens:
  - faturamento: o Vision exige faturamento ativado; com conta paga, uso acima de 1.000 unidades por mês pode ser cobrado;
    sugerido alerta de orçamento;
  - o 403 mostra o motivo informado pelo Google;
  - falha local não é mais "erro do Google";
  - HEIC/AVIF e fotos acima de 7 MB são recusados antes de perguntar (limite de 10 MB do pedido em base64).
- O contador local (VisionBudget) aparece na tela e no diálogo de envio; a leitura não reserva tentativa.
- Com a chave salva, o auxiliar abre em "Buscar foto própria"; depois de salvar a chave, vai para essa aba.
- Testes offline: auxiliar 61/61; Vision 51/51; lote 35/35. Nenhuma chamada externa, chave real não lida.## 2026-12-12 — Multibusca no auxiliar (out/multi)
### Decisões
- Orquestrador com adaptadores independentes no auxiliar: Vision, Commons (SHA-1 + GlobalUsage) e Wikipédias PT/EN
  (allimages SHA-1 + imageusage, hosts fixos, desmarcadas por padrão).
- Modo estrito R$ 0 ligado por padrão: o Vision, que exige faturamento, só com opção explícita.
- Wikimedia só para material público autorizado: recebe o SHA-1 e o título público, nunca a foto nem o nome do arquivo.
- Contato Wikimedia editável, validado e salvo só a pedido, cifrado com DPAPI fora do repositório; "Limpar" apaga.
- Especificação, desenho e limites em `docs/MULTIBUSCA.md`; fornecedores comerciais em `docs/PROVEDORES.md`.

### Verificações
- Auxiliar 121/121 offline, incluindo o TSV real do lote (705 URLs, lista virtual em menos de 1,5 s).
- NetProbe: Vision 51/51, lote 35/35, SHA-1 24/24, globalusage 31/31. Nenhuma chamada real.
- Commit `7d86d09`; relatório completo em `docs/RELATORIO-PRIVORA.html` (PDF gerado localmente, não versionado).

## 2026-12-12 — Linha de base para a 0.3.0 e documentação em dia (Etapa 1)
### Decisões
- Plano de continuação em `docs/PROMPT-CONTINUACAO-OPUS.md` (8 etapas até a 0.3.0).
- O E2E falhava ao reabrir o app por lentidão do próprio teste, não do app; corrigido em `bf9f828`.
- Documentos alinhados ao estado real:
  - IMPLEMENTATION_STATUS, COST_ANALYSIS e KNOWN_LIMITATIONS: o Vision deixou de ser "só simulação";
  - HANDOFF e README passam a citar o auxiliar e a Multibusca;
  - CLAUDE.md registra o remoto privado;
  - TEST_REPORT traz a linha de base nova.

### Verificações
- Unitários 67/67, E2E 24/24, auxiliar 121/121, NetProbe 51/35/24/31, verificação de rede OK (detalhes em TEST_REPORT).

### Próxima ação
Etapa 2: pergunta de idade e declaração de titularidade no auxiliar antes de qualquer envio.

## 2026-12-12 — Proteções do auxiliar antes de qualquer envio (Etapa 2)
### Decisões
- `Safeguards.cs` verifica a declaração antes de ler a foto, nas abas "Buscar foto própria" e "Multibusca":
  - idade de quem aparece: "Menos de 18" ou "Não tenho certeza" bloqueiam e mostram só Take It Down, SaferNet Denúncia e Canal de Ajuda (URLs do catálogo verificado);
  - titularidade: "sou eu" ou autorização documentada, presa à foto escolhida (caminho, tamanho e data de gravação) e consumida pelo envio;
  - arquivo trocado no disco depois da escolha, ou durante a leitura: nada é enviado.
- Durante o envio a aba fica travada e a declaração, em branco; um segundo envio exige responder de novo.
- Confirmações avisam que os dados podem ser processados fora do Brasil. A frase sobre o Google não guardar imagens passou a ser "segundo a documentação do Google; o Privora não consegue verificar".
- O limite local do Vision (900 em 32 dias) é reservado antes de qualquer transporte, inclusive o simulado, para toda requisição ao host do Vision. Testes usam um contador temporário (`VisionBudget.PathOverride`); sem ele, a simulação do Vision falha de propósito.
- Tempo esgotado na Multibusca diz que o envio pode ter sido concluído (e cobrado, no Google).
- Revisão do agente `privacidade`: 8 achados; corrigidos 1–6 e 8. Aceito o 7 (`SearchOwnPhoto` e `MultiSearch.Run` seguem internos ao executável do auxiliar, sem declaração; a janela usa só as versões declaradas). O tempo esgotado ainda não aborta a requisição em curso.

### Verificações
- Auxiliar 190/190 offline (69 verificações novas), NetProbe 51/35/24/31, unitários 74/74, verificação de rede do app OK.
- Nenhuma chamada real; credencial e contato não lidos; contador real do limite não alterado pelos testes.

### Pendências
- Abortar a requisição quando a Multibusca esgota o tempo.
- Revisão jurídica dos textos de transferência internacional (decisão do proprietário).

### Próxima ação
Etapa 3: Fase A no app (aba "Foto íntima", Dossiê para advogado, "Como guardar provas").

## 2026-12-12 — Fase A no app (Etapa 3)
### Decisões
- Nova aba "Foto íntima" em Buscar por imagem (`IntimatePanel.cs`), toda local:
  - idade primeiro; "Menos de 18" e "Não tenho certeza" mostram só Take It Down, SaferNet Denúncia e Canal de Ajuda (`ResourceCatalog.MinorChannels`); o resto do fluxo fica oculto e desativado;
  - trocar a idade com dados na tela pede confirmação antes de descartar;
  - prévias desfocadas por padrão; voltam a desfocar ao trocar de aba, sair da tela ou a janela perder o foco; nome e caminho do arquivo só aparecem com a foto mostrada;
  - busca só em pastas escolhidas, com "É esta foto?" por resultado; endereços opcionais, marcados como conferidos ou declarados;
  - nada é gravado antes de "Criar caso"; o título é "Proteção de foto: <nome do caso>", nunca o nome do arquivo;
  - Google (remoção de imagens íntimas) e StopNCII só abrem após o clique e a confirmação.
- "Dossiê para advogado…" em Meus casos: diálogo com objetivos e observações, aviso antes de exportar, HTML sem imagens, caminhos, nomes de arquivo nem scripts; cópias confirmadas pelo SHA-256 e endereços.
- Página "Como guardar provas" em Mais.
- Onboarding, Canais de ajuda, Privacidade e textos da busca agora apontam para a aba Foto íntima, em vez de proibir o assunto.
- Caso recém-criado abre em Detalhes, com um aviso do que a proteção guarda.
- Revisão do agente `interface`: 12 achados, aplicados 1–10 e 12:
  - foco preservado ao iniciar e terminar a busca;
  - numeração estável das referências;
  - rótulos visíveis nos campos de caminho e pasta;
  - grupo nomeado para a idade;
  - diálogos com rolagem a 200%;
  - botões que quebram linha;
  - onboarding anunciado;
  - "costuma bastar".
- Pendente o 11: o alto contraste ligado com o app aberto só vale ao reabrir.

### Verificações
- Unitários 77/77; 10 novos em `DossierTests` (os 3 de canais e catálogo falharam antes da implementação).
- E2E 28/28, com 4 passos novos:
  - bloqueio de menor;
  - fluxo adulto: prévia desfocada, redesfoque ao sair, idade mantida ao responder "Não", numeração estável, busca em 4 imagens sintéticas com 2 possíveis cópias, "nada salvo antes de criar", site externo só com confirmação;
  - dossiê sem nomes, caminhos nem imagens, e Esc sem gerar arquivo;
  - guia de provas;
  - também: todo controle focável da aba com nome acessível.
- Verificação de rede do app OK; instalador 0.2.0 recompilado.

### Pendências
- Testes manuais: Narrador, escala 125–200%, alto contraste (inclusive trocado com o app aberto), desfoque sob RDP e na miniatura do Alt+Tab.
- Item 11 da revisão (tema reconstruído ao mudar o contraste).

### Próxima ação
Etapa 4: ponte local do auxiliar para o caso (rascunho da ADR-0014 já escrito, fora deste commit).
## 2026-12-12 — Ponte local do auxiliar para o caso (Etapa 4)
### Decisões
- ADR-0014 aceita: arquivo temporário cifrado (DPAPI do usuário atual), em `Privora-Local\ponte\`, com validade de 24 horas. Nota de alteração na ADR-0013.
- Revisão do agente `arquitetura`: "aceitar com ajustes". Todos os ajustes foram aplicados:
  - leitura que retira o arquivo (lote novo nunca é apagado por engano);
  - temporário com nome único;
  - recusa de link, de arquivo acima de 2 MB antes de decifrar e de data futura;
  - recusa de caracteres bidi e de largura zero nos endereços e títulos; host com acentos em punycode;
  - lista separada "a conferir" (`UncheckedLinks`), fora dos modelos de pedido;
  - limpeza ao abrir o app ou o auxiliar, em "Apagar todos os dados" e na desinstalação;
  - limite reconhecido: o DPAPI não impede forja por outro programa da mesma conta, então um lote só traz endereços, desmarcados.
- Auxiliar: botão "Levar ao Privora…", nas abas da foto e da Multibusca, com confirmação.
- App: "Importar do auxiliar…" em Meus casos.
  - Nada vem marcado. Os não marcados são descartados. Cancelar guarda o lote sem renovar o prazo.
  - Os escolhidos entram como "a conferir". "Conferi: abri e vi o conteúdo" move o endereço para os endereços do caso.
- O E2E passou a referenciar o `Privora.Core.dll`, para gravar um lote sintético.

### Verificações
- Unitários 94/94 (17 novos em `BridgeTests`; falharam na compilação antes da implementação).
- Auxiliar 212/212 offline (22 novas).
- E2E 29/29 (1 passo novo).
- Instalador 22/22 (a pasta `ponte` é apagada junto com os dados).
- Verificação de rede do app OK.

### Pendências
- Testar com o Narrador o diálogo de importação e a lista "a conferir".
- Lote vencido só é apagado quando o app ou o auxiliar abre.

### Próxima ação
Etapa 5: checklist guiado de remoção para casos de imagem íntima.
## 2026-12-12 — Checklist guiado de remoção (Etapa 5)
### Decisões
- `RemovalChecklist` (`src/Privora.Core/Checklist.cs`): só para casos de imagem íntima, com cinco passos:
  1. formulário do Google;
  2. StopNCII;
  3. denúncia na plataforma do caso;
  4. notificação do art. 21 (modelo de texto);
  5. SaferNet.
- Link só para endereço do catálogo com https e data de verificação.
  - Sem isso, o passo fica sem link e marcado "a verificar".
  - A plataforma e o art. 21 não têm link inventado.
- Cada passo vira um pedido em rascunho, pelo diálogo "Novo pedido de remoção" já preenchido.
  - O passo conta como feito quando existe um pedido com o mesmo canal, inclusive digitado à mão.
- Art. 21, art. 218-C e LGPD só aparecem como "a confirmar por advogado(a)". Nenhum passo promete remoção.
- Na aba Pedidos de remoção, o checklist vem antes da lista. O aviso "Próximos passos" em Detalhes aponta para ele.

### Verificações
- Unitários 101/101: 7 novos em `ChecklistTests`, que falharam na compilação antes da implementação.
- E2E 30/30, com um passo novo:
  - site oficial só abre com confirmação;
  - nenhum link para plataforma e art. 21;
  - registrar um passo preenche o canal e atualiza o progresso.
- Verificação de rede OK.

### Pendências
- Revisão jurídica dos textos dos passos (decisão do proprietário).
- Endereços de denúncia por plataforma: não incluídos, falta verificação.

### Próxima ação
Etapa 6: senha opcional, backup cifrado e lembretes de prazo ao abrir.
## 2026-12-12 — Senha opcional, backup cifrado e lembretes (Etapa 6)
### Decisões
- ADR-0015: senha opcional (PRV2: DPAPI por fora, envelope `PWD2` por dentro). O envelope usa PBKDF2-SHA256 com 600 mil iterações via CNG, chaves separadas por HMAC, AES-256-CBC e HMAC-SHA256.
- Não existe recuperação de senha. "Esqueci a senha" guarda o arquivo à parte, avisa a cada abertura e permite recuperar os casos com a senha antiga.
- Trocar, remover e criar backup exigem a senha atual.
- Backup `.prvbak`:
  - abre em outro computador só com a senha do backup, que tem pelo menos 12 caracteres;
  - deixa as pastas de fora por padrão;
  - ao restaurar, descarta caminhos de rede e de dispositivo e só acrescenta casos.
- Lembrete de prazos ao abrir: uma vez por dia, só com contagens, desligável em Prazos.
- Decisão do proprietário: o auxiliar "Buscar na internet" fica **fora do instalador** na 0.3.0. O modelo futuro é **chave própria (BYOK)**. Está registrado na ADR-0013, e a análise do que mudaria está em `docs/ANALISE-AUXILIAR-NO-INSTALADOR.md`.
- `docs/PROTOCOLO-VALIDACAO-COBERTURA.md` (Etapa 8) foi escrito e **não foi executado**.

### Verificações
- Unitários 118/118. Os 17 novos estão em `SecurityTests`, que falharam na compilação antes da implementação. Cobrem:
  - vetor de referência do PBKDF2;
  - adulteração e senha errada;
  - teto de iterações;
  - falha ao apagar que mantém a senha;
  - recuperação de arquivo guardado;
  - backup sem pastas e sem caminhos de rede;
  - lembretes.
- E2E 34/34. Os 4 passos novos são:
  - senha e backup (senha atual errada recusada, restaurar sem duplicar);
  - desbloqueio na abertura (senha errada recusada, janela principal só depois);
  - lembrete só com contagens;
  - "Esqueci a senha" até a recuperação.
- Instalador 22/22; build completo e verificações de rede OK.
- Revisão do agente de privacidade: 9 achados.
  - Corrigidos 1 a 7, entre eles a falha ao apagar que tirava a senha, o "Esqueci a senha" sem aviso, o backup que expunha pastas e os caminhos de rede na restauração.
  - Os itens 8 e 9 (senha em `string`, espera que zera ao reabrir) estão registrados como limites na ADR-0015.

### Pendências
- Bloqueio por inatividade e `SecurePassword`.
- Revisão jurídica dos textos.
- Teste manual com Narrador nos diálogos de senha.

### Próxima ação
Etapa 7: versão 0.3.0 (CHANGELOG, instalador e teste de atualização a partir da 0.2.0).
## 2026-12-12 — Versão 0.3.0 (Etapa 7)
### Decisões
- Versão 0.3.0 em `build.ps1`, `App.cs`, `Installer.cs` e `Privora.Core/AssemblyInfo.cs`.
- O auxiliar continua fora do instalador (decisão do proprietário), com o modelo BYOK no futuro. A análise está em `docs/ANALISE-AUXILIAR-NO-INSTALADOR.md`.
- Versão anterior de referência para atualização: a build arquivada da 0.2.0 (`dist\anterior-6f0168a`, hash conferido).
- O desinstalador passou a apagar `privora.dat.senha-esquecida-*` quando a pessoa pede para apagar os dados.

### Verificações
- Unitários 118/118, E2E 34/34, auxiliar 212/212, verificações de rede OK.
- Instalador 30/30 em duas rodadas:
  - atualização 0.2.0 → 0.3.0;
  - atualização 0.1.0 → 0.3.0.
- Nas duas, a versão antiga grava um caso sintético real e a nova o lê. O caminho de instalação tem espaços e acentos.
- O pacote tem 5 arquivos e nenhum segredo ou log. Sem assinatura; o SHA-256 está no TEST_REPORT.

### Pendências
- Windows limpo, assinatura de código, Narrador, escala e contraste alto.
- `dist\Privora-Setup-0.2.0.exe` na raiz de `dist` é uma build local intermediária (código da Etapa 6 com o número 0.2.0), não é a 0.2.0 distribuída. A 0.2.0 de referência está em `dist\anterior-6f0168a`.

### Próxima ação
Decisões do proprietário em aberto, uma de cada vez:
1. validação de cobertura com parceiro;
2. revisão jurídica, licença, orçamento de assinatura e VM limpa;
3. contato Wikimedia;
4. parcerias.
## 2026-12-12 — Decisão do proprietário: cobertura em sites adultos
- A validação será feita **com uma organização parceira**, seguindo `docs/PROTOCOLO-VALIDACAO-COBERTURA.md`.
- Nada foi executado, procurado ou enviado. Nenhum contato foi feito.
- Ainda pendentes:
  - qual parceiro;
  - quem paga o uso do Google Cloud (chave do parceiro ou do titular);
  - revisão jurídica do consentimento;
  - quando rodar.
- Até lá, não se promete cobertura. Correção: o app e o auxiliar dizem só que o Privora não vigia a internet e que resultado vazio não prova ausência. **Não existe** aviso explícito sobre sites adultos; fica como pendência.
- Próxima decisão: revisão jurídica dos textos.
## 2026-12-12 — Aviso de cobertura em sites adultos
### Decisões
- `CoverageNotice` (`src/Privora.Core/Coverage.cs`) traz dois textos, que não prometem nada:
  - **App, aba Foto íntima:** a busca olha só as pastas deste computador e não procura em sites, inclusive sites adultos.
  - **Auxiliar, abas Buscar foto própria e Multibusca, e nas mensagens de resultado (com e sem correspondência):** ainda não foi testado se a busca encontra cópias em sites adultos, e resultado vazio não significa que a foto não esteja lá.
- Os avisos ficam até o protocolo de cobertura rodar com o parceiro.

### Verificações
- Unitários 119/119 (`CoverageNoticeTests`, RED → GREEN).
- Auxiliar 214/214: 2 verificações novas, que falharam na compilação antes da implementação.
- E2E 34/34, com a asserção nova do aviso na aba Foto íntima. Essa asserção não foi vista falhar antes da implementação: o E2E é longo e usa o teclado.
- Instalador 30/30 (atualização da 0.2.0). O instalador 0.3.0 foi refeito; o SHA-256 novo está no TEST_REPORT e em `dist\SHA256SUMS.txt`.

### Próxima ação
Decisão do proprietário: revisão jurídica dos textos.
## 2026-12-12 — Decisão do proprietário: revisão jurídica pro bono
- A revisão será **pro bono** (clínica jurídica universitária ou ONG de direitos digitais), antes de distribuir a 0.3.0 a vítimas. Nenhum contato foi feito.
- Pacote em `docs/revisao-juridica/`:
  - `LEIA-ME.md`: perguntas e o que nunca enviar;
  - `TEXTOS.md` e `dossie-exemplo.html`: gerados com caso sintético por `tools/exportar-textos-juridicos.ps1`, que não lê dados do app nem usa rede.
- Próxima decisão: licença do Privora.
## 2026-12-12 — Decisão do proprietário: licença GPL-3.0
- O Privora passa a ser GPL-3.0 (ADR-0016), em todo o repositório.
- `LICENSE.txt` é o texto oficial, sem alterações (MD5 `d32239bc…fae504`), copiado das licenças do Git portátil, onde 4 cópias idênticas foram encontradas; nada foi baixado.
- Avisos de software livre sem garantia:
  - no app, em Privacidade e dados, com o botão "Ver a licença (GPL-3.0)";
  - no instalador.
- O build do app passou a copiar `LICENSE.txt` e `THIRD_PARTY_NOTICES.txt` para `out\bin`, igual à instalação. O E2E pegou essa falta.
- Verificações:
  - unitários 119/119;
  - E2E 34/34, com o passo novo que abre a licença e confere o texto da GPL-3.0;
  - instalador 30/30 (atualização da 0.2.0);
  - verificações de rede OK.
- O instalador 0.3.0 foi refeito: 223.744 bytes; o SHA-256 está no TEST_REPORT.
- Pendência ao distribuir: entregar o código-fonte correspondente (pacote de fonte revisado, repositório público ou oferta escrita).
- Próxima decisão: orçamento de assinatura de código e VM limpa.
## 2026-12-12 — Decisão do proprietário: assinatura gratuita pela SignPath Foundation
- Requisitos conferidos na fonte oficial (signpath.org e /terms), comparados com o estado do Privora em `docs/ASSINATURA-SIGNPATH.md`.
- Já cumpridos: licença OSI (GPL-3.0), nenhum componente proprietário, desinstalação, metadados do app e do instalador, app sem rede.
- Faltam, e todos dependem de autorização:
  - repositório público;
  - build em CI;
  - versão publicada com página de download;
  - página "Code signing policy" com papéis;
  - MFA;
  - o pedido à SignPath.
- Observação: a editora exibida será "SignPath Foundation", não Privora.
- Nada foi criado, pedido ou publicado.
- Próximo passo sugerido: auditoria local do repositório (conteúdo e histórico) antes de qualquer publicação.
## 2026-12-12 — Auditoria antes da publicação
- Feita só localmente, sobre as 517 versões de arquivo dos 28 commits. Relatório em `docs/AUDITORIA-PUBLICACAO.md`.
- Nenhuma chave, token, segredo, e-mail pessoal, CPF, imagem ou binário no histórico. Os autores dos commits são genéricos (`@localhost`).
- Dados pessoais removidos da versão atual:
  - primeiro nome (4 arquivos);
  - nome de usuário do Windows num log (trocado por `%TEMP%`);
  - nome da conta do GitHub (2 arquivos).
- As versões antigas no histórico continuam com esses dados.
- Recomendação: publicar um repositório novo com histórico único. A decisão é do proprietário.
- As skills de terceiros em `.claude/skills` são MIT/Apache-2.0, compatíveis com a GPL.
## 2026-12-12 — Decisão do proprietário: repositório público novo
- Publicar num **repositório novo com histórico de um único commit**, a partir da versão limpa. O repositório privado atual fica intacto, com todo o histórico.
- A cópia limpa é montada e testada localmente antes. A criação do repositório no GitHub e o envio dependem de confirmação final do proprietário (nome, conta, visibilidade).