# Pesquisa de técnicas e bibliotecas do motor (2026-12-12)

Rótulos:
- **VERIFIED_BY_IMPLEMENTATION**: medido neste repositório;
- **VERIFIED_BY_DOCUMENTATION**: fonte primária consultada hoje ou no estudo anterior;
- **INFERRED**: dedução minha;
- **UNKNOWN**: não sei.

## Técnicas
| Técnica | Situação no Privora | Evidência |
|---|---|---|
| SHA-256 dos bytes | implementado (v0.1) | VERIFIED_BY_IMPLEMENTATION |
| SHA-256 dos pixels canônicos | implementado (v1 do motor) | VERIFIED_BY_IMPLEMENTATION (`CanonicalTests`) |
| PDQ (Meta, BSD) com 24 variantes | implementado (v0.2) | VERIFIED_BY_IMPLEMENTATION; compatibilidade bit a bit com a referência ainda não verificada (ADR-0003) |
| dHash | só diagnóstico | ablação no estudo anterior |
| pHash, aHash, wavelet | não implementados | o PDQ supera o pHash em robustez documentada pela Meta (INFERRED a partir do whitepaper do PDQ); pHash em C++ é GPLv3 |
| SIFT (Lowe 2004) | **implementado em C#** | VERIFIED_BY_IMPLEMENTATION (benchmark). A patente US 6.711.293 expirou em março de 2020 (VERIFIED_BY_DOCUMENTATION no estudo anterior) |
| RootSIFT (Arandjelović & Zisserman 2012) | implementado (ligado por padrão) | ablação em BENCHMARK_RESULTS |
| ORB / BRISK | não implementados | binários, rápidos, menos robustos a escala e desfoque (INFERRED da literatura); candidatos a pré-filtro rápido |
| AKAZE / KAZE | não implementados | difusão não linear, boa repetibilidade, custo alto em C# puro (INFERRED) |
| Teste da razão + vizinho mútuo | implementado | ablação |
| RANSAC de similaridade + mínimos quadrados | implementado | VERIFIED_BY_IMPLEMENTATION; homografia completa não é necessária para cópias digitais (sem perspectiva) e é menos estável com poucos inliers (INFERRED) |
| Cobertura espacial (grade 4×4) e área dos inliers | implementado | reduz o falso positivo de pontos concentrados (logotipos, texto) |
| Consistência fotométrica por blocos (NCC) | implementado | ablação |
| Correspondência por região | implementado de forma implícita: a geometria localiza a região e o NCC confere bloco a bloco | VERIFIED_BY_IMPLEMENTATION (recortes severos, oclusão) |
| Índice PDQ multi-índice (pigeonhole) | implementado | VERIFIED_BY_IMPLEMENTATION (`IndexTests`, `bench index`) |
| Índice de descritores (vocabulário visual / ANN, ex. FAISS, HNSW) | não implementado | necessário para o modo profundo em 100k+ imagens; FAISS é C++ (exige binário nativo) |

## Bibliotecas e modelos
| Componente | Licença | Fonte | Situação |
|---|---|---|---|
| OpenCV ≥ 4.5.0 | Apache-2.0 (≤ 4.4.0: BSD-3) | [opencv.org](https://opencv.org/opencv-is-to-change-the-license-to-apache-2/) (VERIFIED_BY_DOCUMENTATION) | não usado: exige DLLs nativas (download) |
| OpenCvSharp (wrapper) | Apache-2.0 | [SourceForge mirror](https://sourceforge.net/mirror/opencvsharp/) (VERIFIED_BY_DOCUMENTATION, fonte secundária) | candidato se o proprietário autorizar binários nativos |
| Emgu CV | GPLv3 ou comercial pago | [NuGet: licença](https://packages.nuget.org/packages/Emgu.CV/4.4.0.4099/License) (VERIFIED_BY_DOCUMENTATION, texto de 4.4.0) | rejeitado: GPL/custo |
| SSCD (Meta, cópia de imagens) | código MIT; **pesos sem licença explícita**; treinados no DISC21 (CC-BY-NC 4.0) | [GitHub](https://github.com/facebookresearch/sscd-copy-detection) e [arXiv 2610.04151](https://arxiv.org/pdf/2610.04151) | BLOCKED: situação legal dos pesos incerta para uso comercial; exige download e runtime ONNX/PyTorch |
| DINOv2 (Meta) | código e pesos Apache-2.0 (antes CC-BY-NC) | [Hugging Face: dinov2-base](https://huggingface.co/facebook/dinov2-base) (VERIFIED_BY_DOCUMENTATION) | BLOCKED: exige download de pesos (~350 MB no ViT-B) e runtime ONNX; descritor semântico, que pode aproximar fotos diferentes da mesma pessoa ou cena: só como sinal `SEMANTICALLY_SIMILAR` |
| OpenCLIP | código MIT; pesos variam por conjunto de treino | UNKNOWN nesta sessão (não verificado) | BLOCKED; semântico demais para prova de cópia |
| ONNX Runtime | MIT | UNKNOWN nesta sessão (conhecimento prévio, não verificado hoje) | precisaria de DLL nativa e do .NET Standard 2.0 no .NET Framework 4.8 |

## Ablação medida (v1/dev, 2026-12-12)
- O espelho da consulta é o componente que mais rende: +17 TP de 662.
- RootSIFT contra L2 (+2 TP), razão 0,72 contra 0,75 (+1), vizinho mútuo (−1) e 800 contra 400 pontos (0) ficam dentro
  do ruído deste conjunto.
- Sem a verificação por blocos houve +1 TP e 0 FP a mais.
- Os padrões foram mantidos por robustez e congelados antes do teste independente (BENCHMARK_RESULTS §2–3).
- No ensaio anterior, pelo protocolo de pares, a geometria de similaridade com cobertura e blocos acerta 561/592 positivos
  contra 503 do SIFTplus (OpenCV, homografia).
- Em troca, aceita como cópia dois tipos de par que o SIFTplus recusava por exigir ≥ 65% de inliers: quadros vizinhos de
  vídeo real e imagens com a mesma base de conteúdo.
- A próxima técnica a avaliar é um critério de "diferença local significativa", que localiza regiões que mudaram entre
  duas imagens quase iguais e serve para separar tomadas vizinhas. Fica como trabalho futuro, porque mudaria a semântica
  de "cópia modificada".

## Conclusão
Com R$ 0, sem downloads autorizados e sem rede, a melhor relação entre robustez e custo é **PDQ + SIFT verificado em
C#**. Modelos neurais ficam BLOCKED (não REJECTED). O próximo experimento, se o proprietário autorizar o download, é
medir o DINOv2 (Apache-2.0) como **pré-filtro de candidatos** neste mesmo benchmark, sem decidir cópia sozinho.
