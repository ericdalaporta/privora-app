# CHANGELOG

## [0.3.0] — 2026-12-12
Instalador `Privora-Setup-0.3.0.exe` (223.744 bytes), sem assinatura. Atualiza a 0.2.0 e a 0.1.0 mantendo os dados.
O auxiliar "Buscar na internet" continua **fora do instalador** (prévia portátil). Decisão do proprietário: o modelo
futuro é a chave própria de cada pessoa (BYOK), detalhado em `docs/ANALISE-AUXILIAR-NO-INSTALADOR.md`.
### Adicionado
- **Aba "Foto íntima"** no caso (Fase A, ADR-0008):
  - só para maiores de 18 anos;
  - prévias desfocadas;
  - busca de cópias nas pastas escolhidas, com confirmação humana;
  - nada salvo antes de "Criar caso".
- **Dossiê para advogado** e página **Como guardar provas**.
- **Ponte do auxiliar para o caso** (ADR-0014): o auxiliar grava os resultados num arquivo local cifrado, com DPAPI,
  limites e validade de 24 h. O app importa só o que a pessoa marcar, como "links não conferidos".
- **Checklist guiado de remoção** para imagem íntima:
  - passos: Google, StopNCII, plataforma, art. 21 e SaferNet;
  - links só do catálogo verificado;
  - cada passo vira um pedido em rascunho.
- **Senha opcional** (ADR-0015):
  - PBKDF2-SHA256 com 600 mil iterações via CNG, AES-256 e HMAC-SHA256;
  - não existe recuperação; "Esqueci a senha" guarda o arquivo à parte e permite recuperar os casos com a senha antiga.
- **Backup cifrado** `.prvbak`:
  - abre em outro computador com a senha do backup (12 caracteres ou mais);
  - deixa as pastas de fora por padrão;
  - ao restaurar, só acrescenta casos e descarta caminhos de rede.
- **Lembrete de prazos** ao abrir: uma vez por dia, só com contagens, desligável em Prazos.
- **Aviso de cobertura:**
  - na aba Foto íntima: a busca local não procura em sites, inclusive adultos;
  - no auxiliar (Buscar foto própria e Multibusca): ainda não foi testado se a busca encontra cópias em sites adultos.
- Motor visual local e modo rigoroso opcional: ver as entradas abaixo, agora incluídas nesta versão.
### Alterado
- **Licença: GPL-3.0** (antes "todos os direitos reservados"). O texto aparece em Mais > Privacidade e dados e no
  instalador. ADR-0016.
- Auxiliar: declaração de idade e titularidade e aviso de envio internacional antes de qualquer envio.
- Documentação alinhada ao estado real (Vision, auxiliar, Multibusca).
### Corrigido
- O desinstalador, com "apagar dados", também remove os arquivos `privora.dat.senha-esquecida-*`.
- "Apagar todos os dados" que falha no meio (arquivo bloqueado) não tira mais a senha dos dados que ficaram.
### Testes
- Unitários 119/119, E2E 34/34, autoteste do auxiliar 214/214.
- Instalador 30/30 com atualização real a partir da 0.2.0 e da 0.1.0: a versão antiga grava um caso sintético e a
  0.3.0 o lê.
- Caminho de instalação com espaços e acentos. Ver TEST_REPORT.md.
- **Não validado em Windows limpo.**
## [0.3.0] (parte) — precisão do motor e busca visual em catálogo (2026-12-12)
### Alterado
- **Modo rigoroso opcional** de verificação por blocos (ADR-0012), com 70% de concordância em vez de 50%:
  - nos 18.376 pares do ensaio anterior: 561 acertos e 173 FP → 559 e 38;
  - perde todas as cópias com tarja de 35% no v2 (31/35 → 0/35);
  - por isso **não é o padrão**: o app continua com 50% (`privora-engine/1`, sem mudança de decisão).
- Status do Google Cloud Vision corrigido para **só simulação**: não havia código de requisição; antes estava descrito
  como "pronto".
### Adicionado
- `bench pairs`: métricas por faixa (alta, revisão, total exibido, abstenção), por par e por consulta, e FP por tipo
  (`bands-*.csv`); opções `--block-agreement` e `--tag`.
- `bench gen-pairs`: cenas inéditas com negativos difíceis (fundo repetido, quadro vizinho, logotipo compartilhado,
  outra cena) e positivos com oclusão, logotipo, recorte, giro, espelho, escala e recompressão.
- `tools/netprobe`:
  - camada única de rede (`Http.cs`): https, lista de hosts, redirecionamentos manuais, limites, modo desconectado;
  - adaptador TinEye API testado no sandbox oficial (resultados fictícios); produção bloqueada sem conta paga;
  - **busca visual em catálogo limitado** (`catalog-acquire|exclude|derive|query|score`): 91/94 páginas certas no 1º
    lugar e 1 falso alerta (revisão) em 30 imagens ausentes.
- Teste unitário `DefaultKeepsCensorBoxStrictModeStopsRepeatedBackground` (64 no total).
### Corrigido
- `docs/engine/KNOWN_LIMITATIONS.md` tinha trechos corrompidos por um script de geração; reescrito.

## [0.3.0] (parte) — motor visual local (2026-12-12)
### Adicionado
- **Decodificador canônico** (ADR-0009):
  - formato real pelos bytes mágicos (JPEG, PNG, GIF, BMP, TIFF, JPEG XR, WebP, HEIF, AVIF, ICO), nunca pela extensão;
  - limites de bytes e de pixels checados antes de decodificar (proteção contra bomba de descompressão);
  - orientação EXIF aplicada; transparência composta sobre branco;
  - SHA-256 dos pixels, que reconhece cópia visual exata com metadados diferentes.
- **SIFT em C#**:
  - RootSIFT, extração adaptativa para imagens lisas, consulta espelhada;
  - **verificação geométrica**: razão de Lowe, vizinho mútuo, RANSAC de similaridade com refinamento, cobertura
    espacial e conferência fotométrica por blocos (NCC).
- **Classificador explicável** com estados `EXACT_BINARY_MATCH` … `REJECTED`: método, evidências a favor e contra,
  transformações prováveis, indicação de revisão humana e versão do algoritmo.
- **Índice PDQ exato** (multi-índice por pigeonhole, até a distância 31) e **cache de impressões cifrado** (DPAPI),
  versionado e retomável, varrido em lotes.
- **Camada de provedores** (ADR-0010):
  - contratos e registro de capacidades com estados honestos;
  - `QuotaManager`: reserva, idempotência, orçamento R$ 0, limite por minuto, disjuntor, recuo exponencial;
  - normalização e deduplicação de URLs.
- **`Privora.Engine.exe`** (`build.ps1 -Target engine`): `info`, `compare`, `scan`, `codecs`, `providers` e
  `bench gen|run|index`. Gerador de conjuntos A–O e benchmark com métricas completas.
- 16 testes unitários novos: formatos, EXIF, alfa, SHA dos pixels, limites, SIFT, verificação, índice, cache, cotas,
  registro e URLs.
- `bench pairs` (comparação pareada com matrizes de outro ensaio, somente leitura), `version` (hashes dos binários,
  gravados também nos resultados) e gerador v2 (divisão por cena, originais novas, conjunto de baixa textura e quadro
  seguinte deslocado).
- **`tools/netprobe`** (ADR-0011, `build.ps1 -Target netprobe`): ferramenta isolada com rede, fora do `all` e do
  instalador. Faz busca por hash exato no Wikimedia Commons e descoberta por texto no Openverse com comparação local, e
  traz o conector do Cloud Vision desligado.
- Resultados brutos em `docs/engine/results/`; BENCHMARK_RESULTS e IMPLEMENTATION_STATUS.
- Documentação em `docs/engine/` e ADRs 0009, 0010 e 0011.

### Alterado
- **"Buscar por imagem" → "Nas minhas pastas" com foto de referência usa o motor profundo** ("Análise detalhada",
  ligada por padrão). Cada resultado mostra o estado em linguagem simples, as alterações prováveis e "Por que o
  Privora acha isso". Imagens sem informação suficiente ficam separadas, e há um aviso de que o Privora não reconhece
  pessoas e de que quadros vizinhos podem aparecer como cópia. A busca por grupos continua com PDQ.
- `ImageLoader.Fingerprint` passa pelo decodificador canônico. No app, isso endireita fotos com orientação EXIF antes do
  PDQ e trata a transparência de forma determinística.

## [0.2.0] — 2026-12-12
### Adicionado
- Interface refeita com o mínimo de passos: 5 abas (Início, Buscar por imagem, Meus casos, Prazos, Mais) e Ctrl+1…5.
  Início com três cartões e próximos passos. Estados vazios com ação. Linguagem simples ("caso" em vez de
  "incidente"). Nova paleta. Avisos acessíveis ao Narrador.
- **Busca na internet assistida** (ADR-0007): prévia, arrastar e soltar, aviso de dados ocultos (EXIF, XMP, IPTC,
  texto de PNG) e declaração de uso por foto. A cópia limpa sai sem metadados e na orientação certa. Abre Google Lens,
  Bing, TinEye ou Yandex só depois de confirmar, mostra a cobertura ("N de 4") e cria um caso com os links
  encontrados. Sem API, sem scraping, sem upload pelo app.
- Busca nas pastas separada da web: zona de soltar, progresso em duas fases, cancelamento, miniaturas fora da thread
  de interface e nível de confiança com a transformação detectada.
- PDQ com as 8 variantes diedrais (rotações e espelhos) e recortes centrais de 90% e 80%. Regra de pouca informação
  visual (qualidade PDQ < 50: só cópias exatas).
- Teste de atualização real 0.1.0 → 0.2.0 no `installer-test.ps1` (`-Previous`).

### Corrigido
- `Reports.WriteFile`: temporário com nome único; não apaga mais um `.tmp` vizinho.
- Nome do caso acima de 200 caracteres: recusado com mensagem clara, sem cortar em silêncio.
- Caso encerrado ou resolvido: não gera mais alerta de prazo; isso é explicado no caso, em Prazos e no Início.
- Recorte de 5%, rotação de 90° e espelho: de 0/12 para 12/12. Imagens de cor chapada: de 10/10 para 0 pares falsos.
- Revisão de privacidade do fluxo web: limpeza da área de transferência ao sair, trocar de foto e apagar tudo; exclusão
  de temporários restrita à pasta do Privora; aviso quando a cópia limpa está desligada.

## [0.1.0] — 2026-12-11 (primeira versão, greenfield)
### Adicionado
- Pesquisa e viabilidade (RESEARCH, FEASIBILITY, INTEGRATIONS, COST_ANALYSIS) com fontes primárias.
- Especificação do produto (PRODUCT_SPEC) e ADRs 0001–0006.
- Prova de conceito da stack sem downloads (poc/).
- `Privora.Core`: modelo de dados, armazenamento cifrado com DPAPI e escrita atômica, prazos, evidências com SHA-256,
  relatórios HTML/JSON, 4 modelos de notificação pt-BR, catálogo de canais oficiais, estado de integrações,
  porte do PDQ (BSD) + dHash, comparador de imagens com agrupamento e modo referência, log seguro.
- `Privora.App` (WPF): início, incidentes (detalhes, pedidos, linha do tempo, evidências), prazos, modelos,
  comparação de imagens, recursos oficiais, integrações, privacidade (apagar tudo), onboarding, atalhos Ctrl+1..8,
  alto contraste, nomes de acessibilidade.
- `Privora.Setup`: instalador por usuário (~114 KB), desinstalador por manifesto, modo silencioso, rollback de
  atualização.
- Testes: 31 unitários/integração, 16 E2E (UI Automation), 22 de instalador; verificação estática de APIs de rede
  no código-fonte e nos binários.

### Corrigido após revisões independentes de privacidade e qualidade
- Falha ao salvar não deixa mais edições "fantasmas" no modelo (reverte e avisa); exclusão revertida se a gravação falhar.
- Edições pendentes nos detalhes são resolvidas antes de mexer em pedidos, linha do tempo ou evidências.
- Área de transferência: fora do histórico/nuvem do Windows e limpeza após 120 s.
- Exportação JSON sem caminhos locais nem IDs internos; gravação de relatório sem arquivo temporário residual.
- "Apagar tudo" e `/removedata` também apagam cópias em quarentena e arquivos somente leitura.
- Redirecionamento da pasta de dados restrito ao modo de teste.
- Instalador: backup/restauração em atualização com falha; desinstalação recusada (código 3) com o app aberto;
  atalhos só removidos se apontarem para o Privora.
- Comparador: aviso contra uso para vigiar terceiros; confirmação reiniciada a cada análise.
