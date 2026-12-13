# Metodologia do benchmark

Reprodução, sem rede e sem dados pessoais:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Target engine
.\out\bin\Privora.Engine.exe bench gen --photos C:\Windows\Web --out <pasta-fora-do-repo>\data --synthetic 40 --seed 2026
.\out\bin\Privora.Engine.exe bench run --data <...>\data --out <...>\results --split dev --ablation
.\out\bin\Privora.Engine.exe bench run --data <...>\data --out <...>\results --split test
.\out\bin\Privora.Engine.exe bench index --out <...>\results
```

## Originais
- **Papéis de parede do Windows** em `C:\Windows\Web`, lidos no lugar, reduzidos a 1024 px e regravados em JPEG q92 só
  na pasta do benchmark. Nunca vão para o repositório nem são redistribuídos. São cenas fotográficas e renderizações 3D.
- **Cenas procedurais** (`Scene.Render`), uma a cada 3 em retrato: textura de ruído suave, gradiente, 14–23 formas
  (retângulos, elipses, triângulos, palavras) com contorno e gradiente.
- **Deduplicação das originais**: cada original é comparada com as anteriores pelo motor profundo e descartada se for
  cópia. Resultado em `generation-log.txt`. A pasta do Windows tem duplicatas exatas (img101 = img21), versões
  redimensionadas (img0_1920x1200) e recortes (img103 é um recorte ampliado de img26, confirmado visualmente). Também tem
  cenas iguais com outra luz (img102 × img28/img30), que ficam ambíguas como verdade de referência e por isso também são
  descartadas.
- Sem imagens reais de pessoas, íntimas ou vazadas.

## Divisão
- Por original (hash FNV-1a estável do id + semente): 40% **dev** e 60% **test**. Todas as cópias de uma original ficam
  na mesma divisão.
- Cerca de 25% das originais de cada divisão ficam **fora do índice** (conjunto O): suas cópias são negativas.
- Os limiares foram fixados antes do benchmark, a partir da literatura (Lowe 2004, parâmetros do OpenCV) e do estudo
  anterior. As ablações rodam só em dev. Test roda uma vez com a configuração escolhida.

## Conjuntos A–O (transformações geradas)
| Conjunto | Transformações |
|---|---|
| A exata | cópia de bytes; PNG regravado (mesmos pixels); JPEG gravado deitado com EXIF orientação 6 |
| B compressão | JPEG q60, q35, q18 |
| C redimensionamento | 50%, 25%, 120×96 (distorce a proporção, como no estudo anterior) |
| D recorte leve | central 90%, central 80%, deslocado 80×85% |
| E recorte severo | canto 50×50%, canto 32×32% (~10% da área) |
| F espelho | espelho; espelho + JPEG q50 |
| G rotação | 90°; 5° e −15° com canvas ampliado e cantos preenchidos |
| H marca-d'água | "PRIVORA" diagonal repetido com 30% e 55% de opacidade |
| I texto | legendas de meme no topo e na base |
| J captura de tela | foto dentro de tela de celular 720×1480 com barra de status, cabeçalho e comentários (JPEG e PNG) |
| K oclusão | bloco cinza de 18%; bloco preto de 35%; 6 adesivos circulares |
| L combinada | recorte 80% + espelho + 60% + JPEG q35 (protocolo do estudo anterior); rotação 5° + recorte + legenda + JPEG q50; brilho/contraste + espelho + recorte + captura de tela |
| M negativos difíceis | mesma cena procedural em outra "foto": objetos deslocados ±10%, tamanho ±25%, cor ±45, outro ruído de fundo |
| N pouca informação | referências chapadas/gradientes; consulta com cópia exata (positiva) e com outra imagem chapada (negativa) |
| O originais não vistas | 6 transformações de originais fora do índice (negativas) |

## Protocolo
- Busca exaustiva: cada consulta é comparada com **todas** as referências da divisão. O índice PDQ não filtra nada aqui, e
  as métricas de recuperação são exatas.
- Decisão por consulta: a referência de maior pontuação entre os vereditos `IsCopy` (estados até `POSSIBLE_PARTIAL_COPY`).
- Desfechos:
  - positiva → TP (original certa), WRONG (outra original; conta como FP e como FN) ou FN (nenhuma);
  - negativa → FP (alguma) ou TN.
- Métricas:
  - precisão = TP/(TP+FP+WRONG);
  - revocação = TP/(TP+FN+WRONG);
  - especificidade e FPR sobre as negativas; F1;
  - Recall@1/5/10 e mAP pela posição da original na ordenação por pontuação (uma relevante por consulta, AP = 1/posição);
  - FP por par: pares consulta × referência não original declarados cópia;
  - latência p50/p95/p99 por consulta: decodificação, extração e comparação com todas as referências, em paralelo com 7
    threads; os números são de parede com contenção;
  - pico de memória (pico do working set do processo, cumulativo);
  - vazão em pares/s;
  - varredura fria e quente com o cache cifrado.
- Índice: `bench index` usa hashes aleatórios uniformes (1k–1M) e consultas com 0–31 bits trocados e aleatórias. Mede
  construção, memória, latência e revocação contra a busca linear. Hashes PDQ reais não são uniformes, então os buckets
  serão mais desiguais.

## Limitações da metodologia
- Não há fotos de pessoas: pele, cabelo e fundos domésticos, típicos de imagens íntimas, têm textura diferente de papéis de
  parede e formas sintéticas. Os resultados **não** se transferem automaticamente.
- As transformações são geradas pelo próprio WPF, com o mesmo codificador JPEG das referências. Recompressão por redes
  sociais (outros codificadores, crominância 4:2:0, nitidez) não foi simulada.
- A verdade de referência das originais "parecidas" foi decidida pela deduplicação do próprio motor (descarte
  conservador), com conferência visual dos casos ambíguos.

## Conjunto v2 e teste independente (2026-12-12)
- Comando de geração (determinístico):
  `bench gen --photos C:\Windows\Web --out <v2> --synthetic 40 --fresh 20 --low-texture 10 --seed 2026 --previous-manifest <v1>\manifest.csv`.
  O `manifest.csv` ganhou a coluna `scene`.
- **Cena:** é a união (union-find) de originais ligadas por cópia na deduplicação ou pelo mesmo tema de papel de parede
  (`Theme*`, `touchkeyboard`). A divisão é feita por cena, nunca por arquivo.
- **Sem vazamento do dev:** uma cena que tinha qualquer original em dev no v1 continua em dev. As 20 originais novas
  (`sintetica-nova`) e as 10 de baixa textura vão sempre para test.
- **Conjunto P (baixa textura):** 10 originais de formas chapadas (sementes 41 e 51, que falharam nos testes unitários,
  e 700+i). Variantes: exata, JPEG 35, espelho, recorte de 15% com espelho e 60%, e recorte severo de 330×300.
- **M_frame_pan:** variante 3 da cena (objetos movidos) com a câmera deslocada 8% e redimensionada de volta, imitando um
  quadro seguinte de vídeo.
- **Parâmetros congelados** antes da execução de test: os padrões do binário B (SHA-256 em BENCHMARK_RESULTS §1). O test
  foi executado **uma vez**, com `pdq_v02` e `profundo`, e nenhum parâmetro foi alterado depois.

## Protocolo pareado do ensaio anterior (`bench pairs`)
- Pasta somente leitura com `ref_NN.*` como referências. Consultas: os demais arquivos em ordem alfabética.
- Verdade: o índice NN da consulta é igual ao da referência. Todos os pares consulta × referência são avaliados.
- Pontos de operação fixados antes: "cópia" (estado ≤ `POSSIBLE_PARTIAL_COPY`) e "forte" (≤ `PROBABLE_MODIFIED_COPY`).
- `--ref-npy` e `--baseline-npy` leem as matrizes booleanas (consultas × referências) do ensaio anterior e contam, par a
  par, os acertos de ambos, só de um e de nenhum, e o mesmo para os falsos positivos.
- `--fast` roda só o PDQ com variantes, como regressão do caminho do app.
