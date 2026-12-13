# Estado de implementação: motor visual e provedores (2026-12-12)

Legenda:
- `IMPLEMENTED_AND_TESTED`: código, testes automatizados e medição;
- `CLI_ONLY`: funciona em `Privora.Engine.exe` ou `Privora.NetProbe.exe`, mas não no app;
- `READY_FOR_CREDENTIALS`: adaptador com código de requisição real, testado no ambiente de teste oficial, à espera de conta;
- `SIMULATION_ONLY`: não há código de requisição; só uma simulação que não envia nada;
- `BLOCKED`: depende de decisão, conta ou recurso externo;
- `NOT_STARTED`.

## Onde cada coisa funciona

| Capacidade | App (Privora.exe) | CLI do motor | Ferramenta de rede isolada | Estado |
|---|---|---|---|---|
| Decodificação canônica (formato verificado, limites, EXIF, alfa sobre branco) | sim: a busca do app passa por ela | sim | — | IMPLEMENTED_AND_TESTED |
| SHA-256 dos bytes e dos pixels canônicos | sim (comparação de pastas) | sim | — | IMPLEMENTED_AND_TESTED |
| PDQ com 24 variantes (busca por imagem v0.2) | sim | sim | — | IMPLEMENTED_AND_TESTED; regressão idêntica à v0.2 em 18.376 pares |
| SIFT/RootSIFT + RANSAC de similaridade + blocos NCC ("modo profundo") | **sim**, em "Nas minhas pastas" com foto de referência ("Análise detalhada", ligada por padrão) | sim (`compare`, `scan`, `bench`) | — | IMPLEMENTED_AND_TESTED (unitário + E2E) |
| Classificação em 7 estados com evidência explicável | sim, com foto de referência: estado em linguagem simples, alterações prováveis, "Por que o Privora acha isso" e "não dá para decidir" separado | sim | — | IMPLEMENTED_AND_TESTED |
| Busca por grupos (pasta sem foto de referência) | PDQ da v0.2 (comparar todos os pares com SIFT seria lento demais) | — | — | IMPLEMENTED_AND_TESTED |
| Índice PDQ multi-bloco (até 1M) | não | sim (`bench index`) | — | CLI_ONLY |
| Cache cifrado com DPAPI | não | sim (`scan`) | — | CLI_ONLY |
| Registro de provedores e gerenciador de cotas (orçamento R$ 0) | não | sim (`providers`); testes unitários | — | CLI_ONLY |
| Benchmark reproduzível (`bench gen/run/pairs/index`) | — | sim | — | IMPLEMENTED_AND_TESTED |
| Busca por **hash exato** no Wikimedia Commons (SHA-1) | não (o app não tem rede, ADR-0001) | não | sim (`commons`) | CLI_ONLY; testado de verdade em 2026-12-12 |
| **Descoberta por texto** no Openverse + comparação local | não | não | sim (`openverse`) | CLI_ONLY; testado de verdade em 2026-12-12 |
| **Busca reversa visual** (Google Cloud Vision Web Detection) | não no app; o botão "Buscar na internet" abre o auxiliar separado `Privora.VisionHelper.exe` (ADR-0013, prévia portátil) | não | sim: `vision`, `vision-batch` (envia só com credencial e `--send`) e o auxiliar | IMPLEMENTED_AND_TESTED fora do app: contrato offline (51/51, lote 35/35) e um lote real com 8 controles públicos rodado pelo proprietário (8/8 como esperado, 705 URLs). Exige faturamento ativo. Comportamento com conteúdo adulto **não validado** |
| **Multibusca** (Vision + Commons + Wikipédias PT/EN, modo estrito R$ 0) | não | não | auxiliar, aba Multibusca | IMPLEMENTED_AND_TESTED offline (121/121). Consultas reais à Wikimedia dependem do contato do operador |
| **Busca reversa visual** (TinEye API) | não | não | `tineye-sandbox` (sandbox oficial, resultados fictícios) e `tineye` (produção, bloqueado sem credencial) | READY_FOR_CREDENTIALS e BLOCKED (pago). Contrato confirmado no sandbox em 2026-12-12; nenhuma busca real feita |
| **Busca visual em catálogo limitado** (índice local de imagens licenciadas obtidas por APIs oficiais) | não | não | sim (`catalog-acquire`, `catalog-exclude`, `catalog-derive`, `catalog-query`, `catalog-score`) | CLI_ONLY; testado de verdade em 2026-12-12. Não é busca na internet inteira |
| Busca reversa no app por fluxo assistido (abre o site oficial; a pessoa envia) | sim (v0.2, ADR-0007) | — | — | IMPLEMENTED_AND_TESTED (não é uma API) |
| StopNCII / hash em parceiros | não | não | não | BLOCKED (sem API pública; encaminhamento oficial) |
| Modelos neurais (DINOv2, SSCD etc.) | não | não | não | NOT_STARTED (ADR-0009: sem runtime confiável sem pacotes) |
| WebP, HEIC e AVIF | depende do Windows | depende do Windows | — | BLOCKED: sem amostra verificada nesta máquina |
| Validação em Windows limpo e assinatura de código | — | — | — | BLOCKED (VM limpa e certificado) |

## Resultados reais da ferramenta de rede (`tools/netprobe`, 2026-12-12)

1. **Hash exato (Commons):**
   - `File:Example.jpg` (domínio público). A API informou SHA-1 `d01b79a6…efc840`, e o SHA-1 local dos 9.022 bytes
     baixados é igual.
   - `list=allimages&aisha1=` devolveu 1 arquivo, `https://commons.wikimedia.org/wiki/File:Example.jpg`, com mídia em
     `https://upload.wikimedia.org/wikipedia/commons/a/a9/Example.jpg`.
   - O SHA-256 dos bytes dessa URL é `99bd915a…2f582c`, igual ao de referência (e igual ao `example.jpg` do ensaio
     anterior).
   - Controle negativo (imagem sintética nunca publicada): 0 resultados.
2. **Descoberta por texto (Openverse):**
   - A consulta "sunflower" (licenças CC0/BY/BY-SA, `mature=false`) devolveu 8 resultados, de 240 no total.
   - Foram baixadas `https://live.staticflickr.com/6070/6101744035_2566341f3c_b.jpg` ("Sunflower", tony_donnelly,
     CC BY-SA 2.0) e `https://live.staticflickr.com/5458/7188283911_77cfc49e4f_b.jpg` ("Sunflower", Donald Lee Pardue,
     CC BY 2.0).
   - O SHA-256 da primeira é igual ao `flower.jpg` do ensaio anterior.
3. **Comparação local** (sem rede):
   - Original contra a versão modificada aqui (recorte de 80%, espelho, 60% e JPEG 40): `HIGH_CONFIDENCE_COPY`. PDQ com
     diferença de 16; SIFT com 148 de 150 correspondências coerentes, 16/16 regiões e 410/415 blocos.
   - Original contra outro girassol da mesma busca: `REJECTED`.
4. **Busca reversa visual na internet:** nenhuma busca real feita. Nenhum provedor oficial é gratuito e sem risco de
   cobrança (pesquisa em `RESEARCH_REVERSE_SEARCH_APIS.md`).
   - Cloud Vision: **só simulação** nesta rodada. (Atualização: o adaptador real entrou em `b0c40ae`, e o lote real com
     controles públicos foi feito depois; ver a seção "Google Cloud Vision e auxiliar" abaixo.)
   - TinEye: adaptador real em `tools/netprobe/TinEye.cs`, testado no **sandbox oficial** com a chave pública de teste
     que a TinEye publica. Detalhes e números na seção seguinte.

## Rodada de 2026-12-12 (tarde): sandbox TinEye e catálogo limitado

1. **TinEye, sandbox oficial** (`tineye-sandbox`, teste de contrato; não é busca real):
   - O sandbox sempre devolve o mesmo conjunto fictício (a imagem "melon cat"), qualquer que seja a imagem enviada.
   - `GET /search/?image_url=` com a amostra da documentação: HTTP 200, 5 correspondências com página, mídia e data,
     1,8 s. `POST /search/` com uma imagem **sintética** gerada na hora: HTTP 200 e as **mesmas** 5 correspondências
     (prova de que o sandbox ignora a imagem). `GET /remaining_searches/`: 5.000 buscas fictícias.
   - Conferência local: amostra × 1ª imagem devolvida = `HIGH_CONFIDENCE_COPY` (PDQ 4/256). Isso confirma o
     encadeamento resposta → download permitido → motor, e não uma busca.
   - Produção (`tineye`): recusa sem a credencial `Privora/TinEye` no Gerenciador de Credenciais **e** sem
     `--allow-paid-search`. Testado: código 4, nada enviado.
2. **Busca visual em catálogo limitado** (detalhes em `CATALOG_SEARCH.md`):
   - Catálogo `tools/netprobe/catalogo-v1.json` definido antes de qualquer consulta: 8 temas de objetos e paisagens,
     Openverse (CC0/BY/BY-SA, `mature=false`) e Wikimedia Commons.
   - Aquisição: 64 imagens, 80 requisições HTTP, 0 falhas. Revisão visual humana excluiu 2 imagens com pessoas
     (o filtro por palavras não as pegou). Ficaram 47 indexadas e 15 ausentes.
   - Consulta desconectada (0 requisições) de 124 versões alteradas, com nomes aleatórios e só pixels:
     - **91/94 páginas certas no 1º lugar (96,8%)** e 91/94 nos 5 primeiros;
     - 0 páginas erradas no topo e 3 sem resultado;
     - em 30 consultas de imagens ausentes (mesmos temas): **1 falso alerta** na faixa de revisão no modo padrão
       (outra tomada do mesmo bule) e 0 no modo rigoroso;
     - latência p50 de 2,8 s por consulta contra as 47.

Saíram da máquina: o título e o SHA-1 de um arquivo público, o SHA-1 de uma imagem sintética, o texto dos 8 temas, a
URL da amostra da documentação da TinEye e uma imagem sintética enviada ao sandbox. Nenhum arquivo local ou pessoal foi
enviado.

## Google Cloud Vision e auxiliar (atualização de 2026-12-12, noite)

- Adaptador real em `tools/netprobe/Vision.cs` e `VisionBatch.cs`. Só envia com a credencial `Privora/GoogleVision` no
  Gerenciador de Credenciais do Windows e com `--send` (NetProbe) ou com a confirmação explícita (auxiliar).
- Lote real com o manifesto `tools/netprobe/controles-vision.tsv`, rodado pelo proprietário às 17:37:10:
  - 8/8 como esperado: 7 VP e o negativo sintético sem resultado;
  - 705 URLs, com página separada de arquivo;
  - o lote revelou que `/wiki/File:X.jpg` era classificado como arquivo, defeito corrigido com teste.
- `VisionBudget`: no máximo 900 tentativas em 32 dias corridos, reservadas antes do envio, num contador local.
- Auxiliar (`tools/vision-helper`, ADR-0013): configuração da chave, controles públicos, foto própria e Multibusca.
  Fica fora do instalador. Detalhes em `docs/MULTIBUSCA.md`.
- Limites: o índice web do Google não é o Google Lens nem a internet inteira, e o comportamento com conteúdo adulto
  não foi medido.
