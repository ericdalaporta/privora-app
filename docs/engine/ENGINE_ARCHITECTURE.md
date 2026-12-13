# Arquitetura do motor visual (privora-engine/1)

```
arquivo ──► Canonicalizer ──► ImageFingerprint (SHA bytes, SHA pixels, PDQ×24, dHash, formato, EXIF)
              │ formato real (bytes mágicos)          │
              │ limites antes de decodificar          ├──► FingerprintCache (DPAPI, versionado, retomável)
              │ EXIF + alfa→branco                     └──► PdqMultiIndex (candidatos exatos até a distância 31)
              ▼
         luma canônica ──► Sift.Extract (512 px, 400 pts, RootSIFT, adaptativo) [+ espelhada para consultas]
                                         │
referência × candidata ──► VisualEngine.Classify
     1. SHA bytes iguais        → EXACT_BINARY_MATCH
     2. SHA pixels iguais       → EXACT_VISUAL_MATCH
     3. PDQ (ImageComparer)     → alta (≤15) / média / variante (≤24) / pouca informação
     4. SIFT (se PDQ falhou ou foi médio): GeometricVerifier
          kNN 2 + razão 0,75 + mútuo → RANSAC similaridade (4 px) → inliers, razão, RMSE, cobertura 4×4
          → blocos 16×16 com NCC ≥ 0,6 (≥ 50% dos blocos com textura)
     5. MatchVerdict: estado, método, evidências +/−, transformações, revisão humana, versão, pontuação
```

## Arquivos
| Arquivo | Responsabilidade |
|---|---|
| `src/Privora.Core/Imaging/Canonical.cs` | detecção de formato, limites, decodificação canônica, SHA dos pixels |
| `src/Privora.Core/Imaging/ImageAnalysis.cs` | impressão (`ImageLoader.Fingerprint`), PDQ com variantes, agrupamento da v0.2 |
| `src/Privora.Core/Imaging/Sift.cs` | SIFT em C# (pirâmide gaussiana/DoG, extremos, orientação, descritor 128-d) |
| `src/Privora.Core/Imaging/Verification.cs` | pareamento, RANSAC, evidência geométrica e fotométrica |
| `src/Privora.Core/Imaging/Engine.cs` | estados, classificador, índice PDQ, cache, varredura em lotes |
| `src/Privora.Core/Providers.cs` | contratos, registro de provedores, cotas, URLs (ADR-0010) |
| `src/Privora.Engine/*.cs` | CLI, transformações, gerador de dados, benchmark, sonda de codecs |

## Estados e regras
| Estado | Quando | Revisão humana |
|---|---|---|
| EXACT_BINARY_MATCH | SHA-256 dos bytes igual | não |
| EXACT_VISUAL_MATCH | SHA-256 dos pixels canônicos igual | não |
| HIGH_CONFIDENCE_COPY | PDQ ≤ 15, ou PDQ médio confirmado pelo SIFT | não |
| PROBABLE_MODIFIED_COPY | PDQ médio ou variante sem confirmação; ou SIFT verificado com sobreposição ≥ 50% e ≥ 6 regiões | sim |
| POSSIBLE_PARTIAL_COPY | SIFT verificado só numa região (recorte ou oclusão forte) | sim |
| SEMANTICALLY_SIMILAR | reservado para embeddings; nunca conta como cópia; não produzido na v1 | — |
| INSUFFICIENT_INFORMATION | qualidade PDQ < 50 e SIFT sem verificação | — |
| REJECTED | nenhum método passou | — |

O resultado descreve **semelhança visual entre arquivos**. Não afirma identidade de pessoa, autoria nem data de
publicação.

## Escala
- **Modo rápido (PDQ)**: índice multi-índice, consulta exata em microssegundos até 1M (ver `bench index`).
- **Modo profundo**: SIFT para cada par sem confirmação do PDQ, com custo linear no número de referências. Serve para
  pastas de milhares de imagens contra poucas referências (o caso da vítima: poucas fotos próprias contra uma pasta
  suspeita). Para 100k+ referências falta um índice de descritores (ver KNOWN_LIMITATIONS).
- **Cache**: chave = caminho completo + tamanho + data de escrita, invalidado por mudança de versão do algoritmo, salvo
  a cada 256 arquivos.
- **Memória**: descritores (400×128 floats ≈ 200 KB por imagem) e cinza de 8 bits ficam só na memória; nunca são gravados
  em disco, porque descritores também são dados sensíveis.
