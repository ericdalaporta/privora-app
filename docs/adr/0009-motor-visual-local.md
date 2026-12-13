# ADR-0009: motor visual local com canonicalização, PDQ, SIFT em C# e verificação geométrica

- Status: aceito (2026-12-12). Resultados medidos em `docs/engine/BENCHMARK_RESULTS.md`.
- Contexto: no estudo anterior (`Privora-Relatorio.md`, fora do repositório), o Privora v0.2 (só PDQ) teve revocação de
  68,92% e acertou 0 de 24 no recorte + espelho + redução + JPEG. A união com o SIFT do OpenCV, calculada fora do app,
  chegou a 84,97%. A máquina não tem Python. OpenCV e modelos neurais exigem download de binários e pesos, o que pede
  autorização específica (CLAUDE.md). Continua valendo a regra de nada de rede no código (ADR-0001).

## Alternativas consideradas
| Opção | Prós | Contras | Decisão |
|---|---|---|---|
| OpenCV (Apache-2.0) via Emgu CV/OpenCvSharp | SIFT/ORB/AKAZE maduros, rápidos (nativo) | DLLs nativas de ~60–100 MB; download e cadeia de pacotes NuGet; precisa de autorização | adiado |
| Python + OpenCV como processo auxiliar | protocolo do estudo anterior | sem Python na máquina; instalador muito maior | rejeitado |
| SIFT próprio em C# (Lowe 2004; patente expirou em mar/2020) | zero dependências, auditável, roda no csc embutido | mais lento que o nativo; precisa ser validado | **escolhido** |
| ORB/AKAZE/BRISK/KAZE em C# | ORB é rápido | mais código para portar; o SIFT foi o melhor no estudo anterior | não implementados (ver ENGINE_RESEARCH) |
| Embeddings (SSCD, DINOv2, OpenCLIP) via ONNX | robustos a edição forte | exigem runtime ONNX nativo e pesos (download); licença dos pesos varia (SSCD CC-BY-NC) | BLOCKED |

## Decisão
1. **Canonicalização** (`Imaging/Canonical.cs`):
   - o formato real vem dos bytes mágicos, nunca da extensão;
   - limites contra bomba de descompressão (256 MB por arquivo, 150 Mpx no cabeçalho) checados antes de decodificar;
   - orientação EXIF aplicada;
   - alfa composto sobre branco;
   - SHA-256 dos pixels canônicos, que define a cópia visual exata.
2. **Cascata de decisão** (`Imaging/Engine.cs`):
   - SHA-256 dos bytes → `EXACT_BINARY_MATCH`;
   - SHA-256 dos pixels → `EXACT_VISUAL_MATCH`;
   - PDQ com variantes (ADR-0003) → `HIGH_CONFIDENCE_COPY` (≤ 15) ou `PROBABLE_MODIFIED_COPY`;
   - SIFT + verificação → confirma o PDQ médio (sobe para alta confiança) ou encontra o que o PDQ perde. Com área ampla
     sai `PROBABLE_MODIFIED_COPY`; só uma região sai `POSSIBLE_PARTIAL_COPY`, sempre com revisão humana.
3. **SIFT** (`Imaging/Sift.cs`):
   - parâmetros do OpenCV: 3 camadas por oitava, contraste 0,04, borda 10, σ 1,6;
   - imagem reduzida a 512 px no maior lado e 400 pontos mais fortes;
   - RootSIFT;
   - modo adaptativo: com menos de 100 pontos, refaz em resolução maior e depois com metade do limiar de contraste;
   - extração também da consulta espelhada.
4. **Verificação** (`Imaging/Verification.cs`):
   - pareamento: dois vizinhos mais próximos, razão de Lowe 0,75 e vizinho mútuo;
   - RANSAC de similaridade (escala, rotação, translação) com 4 px, semente fixa e refinamento por mínimos quadrados;
   - exige ≥ 12 inliers, razão de inliers ≥ 25%, ≥ 3 de 16 regiões cobertas e escala entre 1/8 e 8;
   - **verificação fotométrica por blocos**: NCC ≥ 0,6 em pelo menos 50% dos blocos 16×16 com textura sobrepostos. Tolera
     mudança de brilho e contraste e oclusão parcial.
5. **Escala**:
   - índice PDQ exato por pigeonhole (16 blocos de 16 bits; garante tudo até a distância 31);
   - cache de impressões cifrado com DPAPI, versionado pela versão do algoritmo, salvo a cada lote de 256 arquivos (dá
     para retomar), com remoção de entradas obsoletas.
6. **CLI** `Privora.Engine.exe`: `info`, `compare`, `scan`, `codecs`, `providers`, `bench gen|run|index`. Não entra no
   instalador.

## Consequências
- (+) Recupera recortes severos, espelhos combinados, capturas de tela e rotações livres, que o PDQ não alcança. Cada
  resultado traz evidências a favor e contra, transformações prováveis e a versão do algoritmo.
- (+) Continua sem rede, sem dependências e sem envio de imagens.
- (−) O SIFT em C# custa cerca de 0,1–0,4 s por imagem e o pareamento força bruta ~10–30 ms por par. No modo profundo,
  pastas grandes ficam lentas. Mitigações: PDQ primeiro e cache. Falta um índice de descritores (vocabulário visual ou
  ANN) para 100k+.
- (−) Imagens muito lisas, como gradientes e céus, geram poucos pontos. Nelas só valem SHA e PDQ.
- (−) Paridade numérica com o SIFT do OpenCV não verificada; implementação própria a partir do artigo e dos parâmetros
  públicos.
- Revisar quando houver autorização para OpenCV/ONNX: comparar com este baseline no mesmo benchmark.
