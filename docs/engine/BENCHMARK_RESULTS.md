# Resultados do benchmark: privora-engine/1 (2026-12-12)

Os arquivos brutos (CSV/JSON) ficam em `docs/engine/results/`. A metodologia está em BENCHMARK_METHODOLOGY.md.

Máquina: Windows 11 IoT Enterprise LTSC 2024, .NET Framework 4.8.1, 7 threads. As latências são de parede, por consulta
contra todas as referências e com contenção. A RAM é o pico do working set do processo inteiro (cumulativo), não de uma
consulta.

## 1. Versões dos binários e equivalência antes/depois

O desenvolvimento rodou com o binário A. Durante a execução otimizei o desfoque gaussiano (mesma ordem de soma) e passei a
pular a verificação por blocos quando a geometria já falhou. Para checar que isso não mudou nenhuma decisão, rodei a
divisão dev de novo com o binário B.

| Binário | Privora.Engine.exe (SHA-256) | Privora.Core.dll (SHA-256) |
|---|---|---|
| A (execução dev original) | `0082e1c0…1035789` | `3ef70336…c529af` |
| B (otimizado, usado em todo o resto) | `15ffa25e…9faba6` | `25d4455c…1c51225` |

- As 1.464 decisões (732 consultas × `pdq_v02` e `profundo`) são **idênticas**: desfecho, estado, original decidida,
  posição no ranking, inliers e transformações não mudaram.
- O modo profundo levou 382,6 s em A e 218,8 s em B; o p95 caiu de 8,5 s para 3,1 s.
- Os hashes completos estão em `results/EQUIVALENCIA-BINARIOS.txt`. `Privora.Engine.exe version` imprime a versão do
  algoritmo e os hashes, e o benchmark grava os mesmos dados no JSON.

## 2. Desenvolvimento: conjunto v1, divisão dev (resultado preliminar)

São 22 referências e 732 consultas (662 positivas e 70 negativas). Os parâmetros foram ajustados nesta divisão, então
**ela não mede generalização**.

| Configuração | TP | FN | FP | Precisão | Revocação | R@1 | mAP | p95/consulta |
|---|---|---|---|---|---|---|---|---|
| pdq_sem_variantes | 223 | 439 | 0 | 100% | 33,7% | 35,1% | 0,486 | 181 ms |
| pdq_v02 (motor do app v0.2) | 354 | 308 | 0 | 100% | 53,5% | 54,8% | 0,655 | 179 ms |
| **profundo** | **573** | **89** | **0** | **100%** | **86,6%** | **87,9%** | **0,908** | 8,5 s (A) / 3,1 s (B) |
| profundo_sem_espelho | 556 | 106 | 0 | 100% | 84,0% | 85,4% | 0,886 | 4,2 s |
| profundo_sem_fotometria | 574 | 88 | 0 | 100% | 86,7% | 88,1% | 0,909 | 7,7 s |
| profundo_sift_l2 (sem RootSIFT) | 571 | 91 | 0 | 100% | 86,3% | 87,6% | 0,906 | 9,7 s |
| profundo_ratio072 | 572 | 90 | 0 | 100% | 86,4% | — | 0,907 | 9,0 s |
| profundo_sem_mutuo | 574 | 88 | 0 | 100% | 86,7% | 88,1% | 0,909 | 8,1 s |
| profundo_800pts | 573 | 89 | 0 | 100% | 86,6% | 87,9% | 0,908 | 8,7 s |

O que a ablação mostrou:
- **O espelho da consulta** é o único componente com ganho claro: +17 TP.
- **RootSIFT, razão 0,75, vizinho mútuo e 800 pontos** mudam no máximo ±2 TP neste conjunto. Ficaram como estavam por
  robustez, não por ganho medido.
- **Verificação por blocos:** sem ela houve 1 TP a mais e nenhum FP a menos. Neste conjunto ela não evitou FP. Mantive a
  verificação, porque ela é a defesa contra cenas parecidas que têm geometria coincidente.
- Os 89 FN são todos de papéis de parede (revocação de 67%). As sintéticas tiveram 100%.

## 3. Teste independente: conjunto v2, divisão test (uma execução, parâmetros congelados)

Os parâmetros padrão foram fixados antes desta execução: são os do binário B, idênticos aos da linha `profundo` acima.
Detalhes do conjunto:
- **Divisão por cena:** originais ligadas por cópia ou pelo mesmo tema de papel de parede ficam juntas, e toda cena que
  já tinha original em dev continua em dev.
- **20 originais novas**, nunca vistas, que vão sempre para test.
- **Conjunto P de baixa textura:** 10 originais de formas chapadas, incluindo as sementes 41 e 51, que falharam nos
  testes unitários.
- **Negativos difíceis M:** outra tomada da mesma cena, a mesma tomada em JPEG 50 e um quadro seguinte com objetos
  movidos e câmera deslocada 8%.

São 47 referências e 1.287 consultas (1.102 positivas e 185 negativas). Por origem das referências: 4 papéis de parede,
16 sintéticas, 15 sintéticas novas, 10 de baixa textura e 2 planas.

| Configuração | TP | FN | FP | Errada | Precisão | Revocação | R@1 | mAP | p50 / p95 por consulta | Pico de RAM |
|---|---|---|---|---|---|---|---|---|---|---|
| pdq_v02 | 604 | 498 | 0 | 0 | 100% | 54,8% | 57,5% | 0,643 | 137 / 210 ms | 396 MB |
| **profundo** | **1.055** | **47** | **0** | **0** | **100%** | **95,7%** | **98,5%** | **0,987** | 3,9 / 5,0 s | 540 MB |

A execução completa levou 674 s (47 referências; extração p50 de 1,1 s por consulta, com espelho e sob contenção).

Revocação por origem (profundo):

| Origem | TP/positivas | Revocação |
|---|---|---|
| sintética (cenas já vistas em dev) | 479/480 | 99,8% |
| sintética nova (nunca vista) | 449/450 | 99,8% |
| papel de parede | 87/120 | 72,5% |
| baixa textura (P) | 38/50 | 76,0% |
| plana | 2/2 | 100% |

> **Os 95,7% não são comparáveis com os 86,6% de dev:** o test tem proporcionalmente mais cenas sintéticas, que são
> fáceis, e só 4 papéis de parede. A comparação justa é por origem: nos papéis de parede foram 67% em dev e 72,5% em
> test.

### Sem pontos distintivos (conjunto P e img105)

| Transformação de P | Resultado (10 originais cada) |
|---|---|
| P_exact | 10 TP (EXACT_BINARY_MATCH) |
| P_jpeg35 | 10 TP (HIGH_CONFIDENCE_COPY, PDQ) |
| P_mirror | 10 TP (HIGH_CONFIDENCE_COPY, PDQ) |
| P_crop15_mirror_scale60 | 6 TP (POSSIBLE_PARTIAL_COPY, enviados para revisão) e 4 FN |
| P_severe_crop_330x300 | 2 TP (POSSIBLE_PARTIAL_COPY) e 8 FN |

- **Sementes 41 e 51** (as dos testes unitários que falharam): exata, JPEG e espelho acertam. O recorte severo continua
  perdido nas duas, e o recorte com espelho só é perdido na 41. Exemplo: o recorte severo da 41 tem só 12 pontos SIFT
  (14 no espelho), e das 10 correspondências nenhuma é coerente.
- **img105** é um papel de parede quase liso: PDQ com qualidade 0 e 0 pontos SIFT. Só acertam a cópia exata, a
  recodificação em PNG, a rotação EXIF e o espelho, todos por SHA dos pixels. As outras 26 variantes ficam sem decisão.
- **Comportamento:** todos os 47 FN do test saíram como `INSUFFICIENT_INFORMATION`, nenhum como `REJECTED`. O motor diz
  "não há informação para decidir" em vez de "não é cópia", e o relatório mostra quantos pontos e regiões existiam.

### Negativos difíceis (M)
- Os 93 negativos difíceis dão 93 TN: 31 outras tomadas, 31 outras tomadas em JPEG 50 e 31 quadros seguintes com câmera
  deslocada.
- Exemplo (`sint_001`, quadro seguinte): PDQ com diferença de 104 de 256; SIFT com 0 pontos coerentes em 1
  correspondência.
- **Limitação:** estes quadros são sintéticos. Com quadros reais consecutivos de vídeo o resultado é outro (seção 4).
- No total foram 0 FP em 185 negativos e 0 decisões pela original errada.

## 4. Comparação pareada com o ensaio anterior (somente leitura)

Conjuntos `photos`, `corpus` e `hold` da pasta acima de Privora, com o mesmo protocolo de pares do `holdout.py`:
- referências `ref_NN`, consultas = os demais arquivos;
- verdade: o índice da consulta é igual ao da referência;
- matrizes `*SIFTplus.npy` (referência) e `*Privora.npy` (v0.2) lidas sem alteração.

Saídas novas em `results/ensaio-anterior-pareado/`. Os pontos de operação foram fixados antes:
- **cópia:** qualquer estado até `POSSIBLE_PARTIAL_COPY`;
- **forte:** até `PROBABLE_MODIFIED_COPY`.

| Conjunto | Pares (positivos) | Referência SIFTplus TP/FP | v0.2 TP/FP | Motor atual "cópia" TP/FP | Motor atual "forte" TP/FP |
|---|---|---|---|---|---|
| photos | 392 (56) | 34 / 0 | 27 / 0 | **41 / 0** | 36 / 0 |
| corpus | 12.800 (320) | 278 / 0 | 242 / 0 | **308 / 133** | 272 / 110 |
| hold | 5.184 (216) | 191 / 31 | 139 / 24 | **212 / 40** | 167 / 28 |
| **total** | **18.376 (592)** | **503 / 31** | **408 / 24** | **561 / 173** | **475 / 138** |

Análise pareada, consulta a consulta, motor atual "cópia" contra a referência:
- **positivos:**
  - acertados pelos dois: 500;
  - só pela referência: 3, no `hold`;
  - só pelo Privora: 61;
  - por nenhum: 28;
- **falsos positivos:**
  - nos dois: 31;
  - só no Privora: 142 (133 no `corpus` e 9 no `hold`);
  - só na referência: 0.

Diferenças de conjunto e de protocolo:
1. **No `corpus`, os 133 FP são todos entre "irmãs":** a referência i contra a consulta de índice i xor 1.
   - O `generate.py` desenha as 42 formas de base com a semente `i//2`, então as duas imagens de cada par compartilham
     essas formas e só se diferenciam por 12 formas desenhadas por cima.
   - O protocolo antigo conta esses pares como negativos. Para um detector de cópia parcial, a maior parte do conteúdo é
     de fato a mesma imagem, e por isso o motor diz `PROBABLE_MODIFIED_COPY` (110) ou `POSSIBLE_PARTIAL_COPY` (23).
   - O SIFTplus não marcou esses pares porque exige pelo menos 65% de inliers. Isso funciona como limiar de
     "quase toda a imagem", não como verificação de cópia.
   - **Logo, a definição de verdade é diferente**, e os percentuais não devem ser comparados diretamente.
2. **No `hold`, os 40 FP vêm de quadros consecutivos reais de vídeo** (basketball1/2 e rubberwhale1/2) e da caixa
   fotografada sozinha contra a caixa na cena.
   - 23 deles saem como `HIGH_CONFIDENCE_COPY`: os quadros são quase idênticos e o PDQ já os marcava na v0.2 (24 FP).
   - Os 4 casos da caixa saem como `POSSIBLE_PARTIAL_COPY`, que vai para revisão.
   - **Este é o limite real do motor**: ele mede reaproveitamento de pixels, não identidade de captura. Dois quadros
     seguidos do mesmo vídeo são, para ele, a mesma imagem levemente alterada.
   - No uso do Privora isso tende a não prejudicar a vítima, porque um quadro vizinho do mesmo vídeo íntimo também é
     conteúdo dela. Mas impede afirmar que "é este arquivo", e o relatório precisa dizer isso.
3. **Fontes diferentes do conjunto sintético.** `photos` usa fotos reais de objetos e cenas (subconjunto do labelme),
   `hold` usa amostras do OpenCV e `corpus` usa formas chapadas.

Regressão do caminho rápido (somente PDQ, o motor da busca do app):
- `bench pairs --fast` reproduz **exatamente** as matrizes `*Privora.npy` da v0.2 nos três conjuntos;
- são 408 TP e 24 FP, com 0 divergências em 18.376 pares;
- a troca do decodificador pelo `Canonicalizer` não mudou nenhuma decisão do PDQ nesses conjuntos.

Tempo e memória do modo profundo nos conjuntos do ensaio anterior:

| Conjunto | Tempo total | p50 / p95 por consulta | Pico de RAM |
|---|---|---|---|
| photos | 4,1 s | 0,42 / 0,68 s (7 referências) | 180 MiB |
| corpus | 28,3 s | 0,56 / 0,80 s (40 referências) | 213 MiB |
| hold | 32,2 s | 0,78 / 1,71 s (24 referências) | 177 MiB |

## 4b. Precisão: modo rigoroso opcional (ADR-0012)

### Unidades de avaliação reconciliadas
- **v2 (seção 3) é por consulta.** A melhor referência decide, e uma consulta negativa é aquela cuja original não está
  entre as referências. Foram 185 negativos, e um FP só conta se uma consulta negativa recebe alguma referência.
- **O ensaio anterior (seção 4) é por par.** Os 18.376 pares são todas as combinações de consulta × referência:
  592 positivos e 17.784 negativos. Toda referência que não seja a certa e que for marcada conta como FP, mesmo que a
  certa também tenha sido marcada e fique em 1º lugar.
- **O mesmo motor/1 nos pares antigos, contado por consulta:** 553 de 592 consultas com a original certa em 1º lugar e
  8 com a original errada em 1º (todas quadros vizinhos do `hold`). Os 173 FP por par viram 8 erros por consulta: na
  maioria, a "irmã" de fundo repetido aparece **junto** com a original certa, abaixo dela.
- **Por que v2 deu 0 FP:** seus negativos difíceis (M) são re-renderizações com todos os objetos movidos. Não havia
  pares de originais diferentes com o mesmo fundo. A v3 (abaixo) inclui esse caso.

### Direção da comparação
App (`ReferenceSearch`) e benchmark (`PairsBenchmark`, `Benchmark`) fazem a mesma coisa:
`VisualEngine.Classify(referência, candidata)`, com a referência carregada sem espelho e a candidata (arquivo
encontrado ou consulta) carregada com a versão espelhada. **A direção é a mesma.**

### FP do motor/1 por classe (saídas brutas existentes, sem rodar de novo)

| Classe do negativo | FP | Faixa | Caminho |
|---|---|---|---|
| Fundo repetido (corpus i xor 1) | 133 | 110 provável + 23 parcial | SIFT |
| Quadros vizinhos de vídeo (basketball, rubberwhale) | 36 | 23 alta + 13 revisão | PDQ (5), PDQ+SIFT (19), SIFT (12) |
| Mesmo objeto em outra cena (box × box_in_scene) | 4 | parcial | SIFT |

- Concordância de blocos: acertos com p10 de 0,77 e mediana de 1,0; FP com p10 de 0,52 e mediana de 0,58.
- Detalhe por par em `results/precisao-varredura-pares-antigos/analise-fp-por-classe-ba0.5.csv`.

### Desenvolvimento: varredura do limiar nos 18.376 pares (execução real, `bench pairs --block-agreement`)
Faixas usadas:
- **alta** = exata, visual exata ou alta confiança;
- **revisão** = provável ou parcial;
- **exibido** = tudo o que o app mostra como resultado (alta + revisão);
- **abstenção** = informação insuficiente, que o app mostra à parte como "não dá para decidir".

| Limiar | Alta TP/FP | Revisão TP/FP | Exibido TP/FP | Precisão (exibido) | Recall (exibido) | FP por mil negativos | Abstenção TP/FP |
|---|---|---|---|---|---|---|---|
| 0,50 (padrão) | 397 / 23 | 164 / 150 | 561 / 173 | 76,4% | 94,8% | 9,73 | 15 / 205 |
| 0,60 | 397 / 23 | 163 / 44 | 560 / 67 | 89,3% | 94,6% | 3,77 | 15 / 205 |
| 0,65 | 397 / 23 | 163 / 22 | 560 / 45 | 92,6% | 94,6% | 2,53 | 15 / 205 |
| **0,70 (rigoroso)** | **397 / 22** | **162 / 16** | **559 / 38** | **93,6%** | **94,4%** | **2,14** | 15 / 205 |
| 0,72 | 395 / 21 | 162 / 15 | 557 / 36 | 93,9% | 94,1% | 2,02 | 15 / 205 |
| 0,75 | 392 / 19 | 155 / 16 | 547 / 35 | 94,0% | 92,4% | 1,97 | 15 / 205 |
| 0,80 | 389 / 13 | 124 / 21 | 513 / 34 | 93,8% | 86,7% | 1,91 | 15 / 205 |

- **Cobertura:**
  - pares exibidos como resultado: 3,2% com 0,70 (4,0% com 0,50);
  - abstenções: 220 pares (1,2%); 15 positivos (2,5%) ficam sem decisão, e não como "não é cópia".
- **Faixa alta isolada com 0,70:** precisão de 94,7%, recall de 67,1% e 1,24 FP por mil negativos.
- **Faixa de revisão isolada:** precisão de 91,0% (era 52,2%).
- **Meta (≥ 503 acertos com ≤ 31 FP): não alcançada.**
  - O melhor compromisso é 0,70, com 559 acertos e 38 FP. Mesmo 0,80 ainda tem 34 FP e perde 48 acertos.
  - Os 22 FP da faixa alta são quadros vizinhos quase idênticos, que o PDQ marca antes de qualquer verificação. São os
    mesmos 24 da v0.2, menos 2.
  - Dos 16 FP da faixa de revisão, 4 são irmãs de fundo repetido (concordância de 0,71 a 0,75) e os outros 12 vêm do `hold`,
    principalmente de quadros vizinhos (concordância de 0,82 a 0,99, ou seja, praticamente iguais).
- **Por consulta com 0,70:** 552/592 em 1º lugar, com 7 na original errada (eram 553 e 8).

### Validação em cenas inéditas v3 (uma execução por configuração, regra pré-registrada)
- **Conjunto:** `bench gen-pairs --n 30 --seed 777000`, com 30 originais (cena-base + objetos por cima; 10 com
  logotipo de canto).
- **Positivos:** 11 por original, 330 no total: mesma, JPEG 30, 30% do tamanho, espelho, recorte central, recorte de
  canto, tarja de 20%, adesivos, marca d'água, giro de 12° + recorte, e combinação.
- **Negativos difíceis:** 100 no total:
  - fundo repetido (mesma base, outros objetos);
  - quadro vizinho (objetos movidos + panorâmica de 3%);
  - logotipo compartilhado (outra cena com o mesmo logotipo);
  - outra cena.
- **Pares:** 12.900.

| Configuração | Alta TP/FP | Revisão TP/FP | Exibido TP/FP | Precisão | Recall | FP por mil negativos | FP: fundo / quadro / logotipo / outra |
|---|---|---|---|---|---|---|---|
| 0,50 | 180 / 0 | 150 / 60 | 330 / 60 | 84,6% | 100% | 4,77 | 30 / 30 / 0 / 0 |
| **0,70** | 180 / 0 | 150 / 58 | 330 / 58 | 85,1% | 100% | 4,61 | 28 / 30 / 0 / 0 |

- Por consulta: 330/330 em 1º lugar nas duas configurações. Das 100 consultas negativas, recebem algum candidato
  58 com 0,70 e 60 com 0,50: só os tipos fundo e quadro.
- **Regra pré-registrada cumprida** (FP ≤ e acertos ≥ −2%). A regressão do v2 abaixo mostrou um custo que o v3 não
  media, e por isso 0,70 **não** virou padrão (ADR-0012).
- **Leitura honesta:** nestas cenas, fundo e quadro compartilham cerca de 65% dos pixels com a original.
  - O motor os põe na faixa de revisão ("pode ser uma cópia, confira"), nunca em alta confiança.
  - O limiar quase não ajuda aqui, porque a parte que coincide é idêntica de fato.
  - Logotipo compartilhado e outra cena: 0 FP.

### Regressão no teste v2 com 0,70 (mesmo comando da seção 3, 1.287 consultas)

| Limiar | TP | FN | FP | Errada | Revocação | R@1 | mAP | p95 por consulta |
|---|---|---|---|---|---|---|---|---|
| 0,50 (padrão, seção 3) | 1.055 | 47 | 0 | 0 | 95,7% | 98,5% | 0,987 | 5,0 s |
| 0,70 | 1.022 | 80 | 0 | 0 | 92,7% | 95,5% | 0,964 | 8,1 s (máquina mais carregada) |

- Saídas brutas: `results/precisao-regressao-v2-ba0.70/`. A varredura está em `results/precisao-varredura-pares-antigos/`
  e o v3 em `results/precisao-validacao-v3-inedito/`.
- As 33 perdas são todas de tarja:
  - `K_patch35`: de 31/35 para **0/35**;
  - `K_patch18`: de 34/35 para 32/35;
  - por origem, 16 sintéticas vistas, 15 sintéticas novas e 2 papéis de parede.
- Nenhuma virou `REJECTED`: todas foram para `INSUFFICIENT_INFORMATION`. Nenhum ganho.
- Exemplo (`sint_001`, tarja de 35%): 411 de 679 blocos concordam (0,61). No padrão é `PROBABLE_MODIFIED_COPY`; com
  0,70 a verificação falha.
- **Causa:** uma tarja chapada sobre a original e um objeto chapado diferente desenhado sobre o mesmo fundo são, em
  pixels, a mesma operação. Um limiar de concordância não separa os dois casos.

### Decisão
- **Padrão do app: 0,50** (`privora-engine/1`, sem mudança de decisão).
- **0,70 é modo rigoroso opcional:** `bench pairs --block-agreement 0.7` e `catalog-query --block-agreement 0.7`.
- **O melhor compromisso para a meta** (≥ 503 acertos com ≤ 31 FP nos pares antigos) é o modo rigoroso, com 559 acertos
  e 38 FP. A meta não foi alcançada, e o modo custa as cópias com tarja grande.
- **No padrão, a faixa alta já separa bem:** 397 acertos e 23 FP nos pares antigos (94,5% de precisão); 0 FP no v2 e
  no v3. O que o app mostra como "pode ser uma cópia, confira" concentra os FP: 150 nos pares antigos, 60 no v3.

## 5. Escala do índice PDQ (`bench index`)

Hashes aleatórios uniformes; busca exata até a distância 31 (princípio da casa dos pombos, 16 blocos de 16 bits).

| Referências | Construção | Memória | Consulta p50 / p95 | Busca linear p50 | Revocação vs linear |
|---|---|---|---|---|---|
| 1.000 | 3 ms | ~2 MB | 6,6 / 11,9 µs | 33,7 µs | 100% |
| 10.000 | 33 ms | ~18 MB | 24,7 / 49,2 µs | 338 µs | 100% |
| 100.000 | 671 ms | ~100 MB | 191 / 274 µs | 3,6 ms | 100% |
| 1.000.000 | 8,2 s | ~278 MB | 1,2 / 1,4 ms | 37,1 ms | 100% |

Hashes PDQ reais se agrupam mais que hashes aleatórios. Com eles, os buckets ficam mais cheios e as consultas mais lentas
do que nesta medição. O modo profundo (SIFT) **não tem índice**: com 47 referências custa cerca de 4 s por consulta.

## 6. Cache cifrado (varredura de pasta)
- v1/dev, 24 arquivos: varredura fria em 566 ms e quente em 26 ms (24 acertos); cache de 25,9 KB.
- v2/test, 47 arquivos: fria em 1.235 ms e quente em 34 ms; cache de 50,3 KB.
