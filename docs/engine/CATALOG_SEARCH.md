# Busca visual em catálogo limitado (2026-12-12)

**O que é:** a ferramenta isolada recupera a página de origem de uma imagem pública a partir **só dos pixels** de uma
versão alterada. A busca cobre só um índice local, montado antes a partir de um catálogo fixo.

**O que não é:**
- não é busca na internet inteira;
- não acha cópias fora do índice;
- uma busca sem resultado não prova que a imagem não existe na web.

Fica só em `tools/netprobe` (ADR-0011). Está fora do app, do `build.ps1 -Target all` e do instalador.

## Etapas separadas

| Etapa | Comando | Rede | O que faz |
|---|---|---|---|
| 1. Aquisição | `catalog-acquire --catalog tools\netprobe\catalogo-v1.json --out <índice>` | sim, só hosts permitidos | segue a regra do catálogo; grava imagem, página, mídia, licença, autor e SHA-256; agrupa duplicatas |
| 1b. Revisão | `catalog-exclude --index <índice> --ids a,b --reason "..."` | não | uma pessoa revisa as imagens e exclui o que não pode ficar (por exemplo, pessoa visível); fica registrado no manifesto |
| 2. Derivação | `catalog-derive --index <índice> --queries <consultas> --answers <gabarito>` | não | 2 versões alteradas por imagem (indexadas **e** ausentes), recodificadas sem metadados, com nomes aleatórios; gabarito em outra pasta |
| 3. Consulta | `catalog-query --index <índice> --queries <consultas> --out <resultado>` | não | recebe só as consultas e o índice; o motor (referência = imagem do índice, candidata = consulta) devolve até 5 páginas |
| 4. Pontuação | `catalog-score --results <resultado>\resultados.csv --answers <gabarito> --out <pontuação>` | não | confere a URL da página com o gabarito |

- **Modo desconectado:** nas etapas 1b a 4, a única classe com rede (`Http`) lança erro em qualquer chamada. A consulta
  registrou 0 requisições.
- **Limites de rede da aquisição:**
  - só `https`, numa lista fixa de hosts (APIs do Openverse e do Commons, `upload`/`thumb.wikimedia.org` e
    `live.staticflickr.com`);
  - redirecionamentos seguidos manualmente, no máximo 3, cada destino conferido de novo;
  - resposta limitada a 20 MB e timeout de 30 s;
  - só JPEG ou PNG decodificável.
- **Texto externo:** títulos, etiquetas e autores vindos das APIs são guardados como dados. Eles não mudam o que a
  ferramenta faz.

## Catálogo `catalogo-v1` (definido antes de qualquer consulta)

- **Temas:** farol, girassol, maçã vermelha, bule, moinho de vento, veleiro, ponte coberta e lago de montanha.
- **Openverse:**
  - fotos com licença CC0, BY ou BY-SA, de flickr e wikimedia, com `mature=false`;
  - por tema, os 6 primeiros que passam nos filtros: posições 1 a 4 entram no índice; 5 e 6 ficam **ausentes** (só
    como consultas, parecidas com as indexadas por serem do mesmo tema).
- **Commons:** por tema, os 2 primeiros arquivos bitmap com licença declarada, todos indexados.
- **Filtros:**
  - palavras que indicam pessoas no título ou nas etiquetas;
  - lado menor de pelo menos 480 px.
- **Duplicatas:** cópias quase certas entre itens formam um grupo; qualquer página do grupo conta como certa.

## Resultado real (2026-12-12, motor `privora-engine/1`)

**Aquisição:**
- 64 imagens (48 do Openverse/flickr e 16 do Commons), 80 requisições, 0 falhas e 0 duplicatas;
- licenças: CC BY 2.0/4.0, CC BY-SA 2.0/4.0, CC0, domínio público, GFDL e KOGL tipo 1, todas no `manifest.csv`.

**Revisão visual:**
- 2 imagens com pessoas passaram pelo filtro de palavras e foram excluídas, com os arquivos apagados: uma indexada e
  uma ausente;
- ficaram 47 indexadas e 15 ausentes.

**Consultas:** 124 no total, sendo 94 de imagens indexadas e 30 de ausentes. As alterações foram:
- recorte de 70% + JPEG 70;
- espelho + metade do tamanho + JPEG 60;
- giro de 8° + recorte;
- legenda + redução;
- brilho + recorte + JPEG 50;
- moldura de captura de tela + redução.

| Medida | Padrão (blocos 0,50) | Rigoroso opcional (0,70) |
|---|---|---|
| Página certa no 1º lugar | **91/94 (96,8%)** | 91/94 (96,8%) |
| Página certa entre os 5 primeiros | 91/94 (96,8%) | 91/94 (96,8%) |
| Página errada no 1º lugar | 0 | 0 |
| Sem resultado (abstenção) | 3 | 3 |
| Falsos alertas em imagens ausentes | **1/30**, na faixa de revisão ("provável"), 0 em alta confiança | 0/30 |
| Latência por consulta contra as 47 | p50 2,8 s; p95 4,6 s; pico de 425 MiB | p50 5,6 s; p95 8,2 s (máquina mais carregada) |
| Requisições de rede na consulta | 0 | 0 |

- **As 3 abstenções:** uma foto noturna quase toda preta (2 versões) e um desenho de pouca textura com legenda.
- **O falso alerta do padrão:** outra tomada do mesmo bule, do mesmo fotógrafo e no mesmo cenário (`ov04_6` ausente ×
  `ov04_2` indexada). É o caso "mesma cena, outra foto", que o motor trata como possível cópia a conferir.

Acerto por alteração no 1º lugar (igual nos dois modos):

| Alteração | Acerto |
|---|---|
| Brilho + recorte | 17/17 |
| Espelho + metade | 12/13 |
| Giro + recorte | 19/19 |
| Legenda + redução | 14/15 |
| Moldura de captura | 15/16 |
| Recorte de 70% | 14/14 |

Saídas brutas em `results/catalogo-v1/`: manifesto com origem e licença, gabarito, resultados e pontuação. As imagens
não vão para o repositório; a aquisição as baixa de novo.

## Limitações

- Índice pequeno (47 imagens). A busca é linear: cada consulta é comparada com todas as imagens do índice. Para
  milhares de imagens seria preciso pré-filtrar pelo índice PDQ (`bench index`) antes do modo profundo.
- O catálogo depende das respostas atuais das APIs. Repetir a aquisição em outro dia pode trazer outras imagens.
- O filtro de pessoas por palavra é insuficiente: a revisão visual humana é obrigatória antes de usar o índice.
