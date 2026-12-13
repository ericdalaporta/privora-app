# ADR-0011: ferramenta isolada de teste de rede (`tools/netprobe`)

- Status: aceito (2026-12-12), por pedido explícito do proprietário: "comprovar a busca real na internet. Preserve o
  núcleo e o instalador offline. Em ferramenta de teste isolada…".
- Contexto: a ADR-0001 proíbe rede no app, e o `build.ps1` verifica isso em `src/` e nos binários distribuídos. Para
  provar descoberta real é preciso falar com APIs oficiais, sem enfraquecer essa garantia.
- Alternativas:
  1. conectores dentro de `src/`: quebram a ADR-0001 e o instalador offline;
  2. **executável separado em `tools/netprobe`, fora de `src/`, com alvo de build próprio que o `all` nunca compila e que
     nunca entra no instalador**;
  3. scripts PowerShell avulsos: menos auditáveis e sem reutilizar o motor de comparação local.
- Decisão: opção 2. `Privora.NetProbe.exe` (`build.ps1 -Target netprobe`, saída em `out\netprobe`):
  - `commons`: Wikimedia Commons API. Lê o SHA-1 de um arquivo público conhecido, baixa os bytes, confere SHA-1 e
    SHA-256, busca por `list=allimages&aisha1=`, baixa de novo a URL retornada e compara o SHA-256. Inclui um controle
    negativo com imagem sintética nunca publicada.
  - `openverse`: busca por texto, sem chave. Baixa duas imagens licenciadas, cria localmente uma versão modificada e
    compara no motor local (com controle negativo).
  - `vision`: **só simulação** do Google Cloud Vision Web Detection. Não há código de requisição; a simulação só
    descreve o pedido, sem enviar nada. (Correção de 2026-12-12: antes estava descrito como "preparado".)
- Regras do código: User-Agent genérico, sem dados pessoais; limite de 20 MB por resposta; tempo limite de 30 s; nenhuma
  credencial; nenhum arquivo local ou pessoal enviado. Só vão para fora um SHA-1 de arquivo público e um texto de busca.
- Consequências:
  - (+) Prova real e reproduzível de dois caminhos de descoberta: hash exato e texto.
  - (+) O app, o núcleo, o motor CLI e o instalador continuam sem rede, e as verificações do build seguem iguais.
  - (−) Não há busca reversa visual automática. Não existe provedor oficial gratuito sem risco de cobrança: Bing Visual
    Search foi aposentado, Cloud Vision exige faturamento, TinEye é pago e serviços que raspam o Google Lens não são
    oficiais.
  - (−) A busca por SHA-1 no Commons só acha cópias byte a byte já publicadas lá. Não serve para imagem íntima, que não
    deve estar no Commons, e cuja consulta revelaria o hash a terceiros. Uso previsto: fotos não íntimas da própria pessoa.

## Adendo de 2026-12-12 (tarde)
- Toda a rede passou para uma classe só (`tools/netprobe/Http.cs`):
  - `https` obrigatório e lista fixa de hosts;
  - redirecionamentos manuais (no máximo 3, cada destino conferido de novo);
  - limite de 20 MB e timeout de 30 s;
  - **modo desconectado**, que faz qualquer chamada falhar.
- `tineye-sandbox` / `tineye`: adaptador real da TinEye API.
  - Testado só no **sandbox oficial**, com a chave pública de teste publicada pela TinEye. O sandbox devolve sempre o
    mesmo conjunto fictício.
  - A produção exige conta paga, a credencial `Privora/TinEye` no Gerenciador de Credenciais (lida pela API do
    Windows, nunca registrada em log) e `--allow-paid-search` a cada execução.
- `catalog-*`: busca visual em catálogo limitado (`docs/engine/CATALOG_SEARCH.md`).
  - A aquisição usa só as APIs oficiais do Openverse e do Commons. Revisão, derivação, consulta e pontuação rodam no
    modo desconectado.
  - O gabarito fica numa pasta separada que a consulta não recebe.
- Continua valendo: fora do app, fora do `all` e fora do instalador.

## Adendo de 2026-12-12 (MVP de busca reversa)
- `vision`: adaptador **real** do Cloud Vision Web Detection, aprovado pelo proprietário. Substitui a simulação.
  - Imagem em base64 no corpo (não precisa ser publicada); chave no cabeçalho `X-goog-api-key`, lida de
    `Privora/GoogleVision` no Gerenciador de Credenciais, nunca em URL, argumento, arquivo ou log.
  - Só envia com `--send`. Separa "pesquisa realizada" (com ou sem correspondência) de "não foi possível pesquisar"
    (cota, chave/faturamento, erro do fornecedor, rede). Semelhantes não contam como reprodução.
  - `--private` (controle sensível do proprietário): não grava nome, URLs nem resposta; recusa `--verify`.
  - `--verify` (só controles públicos): baixa até 5 arquivos devolvidos de qualquer host `https` com endereço público e
    compara no motor local. É a única exceção à lista fixa de hosts, e só para GET sem cabeçalhos.
- `vision-selftest`: 34 testes de contrato **simulados**, sem rede. Não provam busca real.
- `vision-proof.ps1`: 3 controles públicos do Commons + 1 negativo sintético.
- `commons-sha1-acquire` / `-query` / `-score`: busca de cópia exata no Commons a partir só dos bytes. A aquisição usa
  nomes e grava consultas opacas (`qNN`) e o gabarito em outra pasta. A consulta envia só o SHA-1 (com `maxlag=5`,
  pausas e nova tentativa em 429/503). A pontuação roda sem rede. Rótulo das variantes vem da comparação dos bytes.
- Vision, revisão: HTTP 200 com erro e resultados = resultado **parcial** (válido, marcado); erro sem resultados nunca
  vira "sem correspondências"; 403 `RATE_LIMIT_EXCEEDED` = cota; resposta gravada passa pela remoção da chave.
## Adendo de 2026-12-12 (política de contato da Wikimedia, globalusage e pré-teste do Vision)
- A política de User-Agent da Wikimedia Foundation exige contato do operador (e-mail, URL ou usuário wiki). As
  execuções anteriores no Commons usaram User-Agent **sem contato**, em desacordo com essa exigência.
- Agora toda requisição a host Wikimedia é recusada **antes da rede** sem `PRIVORA_NETPROBE_CONTACT`, definida só pelo
  proprietário (nunca inventada nem preenchida por padrão). Com contato, o User-Agent leva "bot" e o contato.
- `commons-globalusage`: usos do **mesmo** arquivo do Commons em páginas de projetos Wikimedia, a partir só dos títulos
  achados por SHA-1; amostra com HTTP 200 e conferência de incorporação por `prop=images` na própria wiki. Hoje
  bloqueado (sem contato): só contrato simulado.
- `vision-precheck` e `vision-proof.ps1`: pré-teste sem rede; sem credencial, para antes de baixar ou enviar (código 6,
  diferente de "0 resultados").
## Adendo de 2026-12-12 (prova do Vision independente do contato da Wikimedia)
- `tools/netprobe/controles-vision.tsv` fixa 8 controles públicos pelo SHA-1 dos bytes: 4 originais, 3 variantes e 1
  negativo sintético. `vision-controls` copia para `out/controles-publicos` (fora do git) só o que bate com o
  manifesto. `vision-batch` só envia arquivo listado e conferido; o que não está no manifesto nunca sai da máquina.
- `vision-proof.ps1` não baixa mais nada da Wikimedia: a prova real do Vision depende só da credencial.
- `Http.Transport`: substituição do transporte usada **só** nos testes de contrato. As travas (política da Wikimedia,
  modo desconectado, lista de hosts) rodam antes, e nenhum socket é aberto quando ela está definida.