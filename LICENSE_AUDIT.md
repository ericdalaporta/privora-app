# LICENSE_AUDIT — Auditoria de licenças (2026-12-11)

## Componentes distribuídos no instalador
| Componente | Origem | Licença | Uso comercial | Obrigações | Situação |
|---|---|---|---|---|---|
| Privora (app, core, setup, auxiliar, ferramentas) | Este repositório | **GPL-3.0** (decisão do proprietário, 2026-12-12; ADR-0016) | Sim | Entregar o código-fonte correspondente junto com o binário (ou oferta escrita), manter avisos e a licença, sem garantia | LICENSE.txt = texto oficial (MD5 `d32239bc…fae504`); aviso no app e no instalador. Falta: fonte junto do instalador ao distribuir |
| Porte do PDQ (`Imaging/Pdq.cs`) | facebook/ThreatExchange `pdq/cpp` | BSD 3 cláusulas ("BSD License", Meta Platforms, Inc. and affiliates) | Sim | Manter aviso de copyright, condições e isenção em fonte e documentação binária; não usar nome "Facebook" para endosso | Cumprido: cabeçalho no fonte + THIRD_PARTY_NOTICES.txt instalado e exibido no app/instalador |
| Mediana (conceito Torben) | torben.h (N. Devillard) | Domínio público | Sim | Nenhuma | Implementação própria por ordenação; nada copiado |
| Ícone | Gerado por `tools/make-icon.ps1` | Próprio | Sim | — | — |
| .NET Framework 4.8.1 / WPF / WIC / DPAPI | Componentes do Windows | Licença do Windows | Sim (não redistribuídos) | — | Não incluídos no instalador |

**Dependências transitivas:** nenhuma — não há pacotes NuGet/npm. Verificado pela lista de referências em `build.ps1`
(somente assemblies do .NET Framework).

## Ferramentas de desenvolvimento (não redistribuídas)
| Ferramenta | Licença | Observação |
|---|---|---|
| csc.exe / MSBuild 4 (.NET Framework) | Windows | Embutidos |
| Skills do projeto (.claude/skills) | MIT / Apache-2.0 (ver LICENSE em cada pasta) | Não fazem parte do produto |

## Código aberto ≠ permissão de API
StopNCII, Take It Down, ThreatExchange e Project Arachnid **não** concedem acesso a APIs por terem componentes abertos;
o Privora apenas encaminha aos sites oficiais (ADR-0004).

## Motor visual (2026-12-12, ADR-0009)
| Componente | Origem | Licença | Situação |
|---|---|---|---|
| SIFT (`Imaging/Sift.cs`) | Implementação própria a partir de Lowe (IJCV 2004) e dos parâmetros públicos do OpenCV (Apache-2.0); nenhum código copiado | Próprio; patente US 6.711.293 expirada (mar/2020) | Sem obrigações de terceiros |
| RootSIFT, RANSAC, NCC | Técnicas publicadas; implementação própria | Próprio | — |
| `Privora.Engine.exe` (CLI/benchmark) | Este repositório | Mesma do Privora | Não entra no instalador |
| Imagens do benchmark | `C:\Windows\Web` (lidas no lugar, não redistribuídas) e cenas procedurais | Licença do Windows / próprias | Fora do repositório |
| OpenCV, OpenCvSharp, Emgu CV, ONNX Runtime, SSCD, DINOv2, OpenCLIP | Avaliados, **não** incluídos | ver `docs/engine/ENGINE_RESEARCH.md` | Emgu CV rejeitado (GPLv3 ou pago); pesos do SSCD sem licença explícita |

Dependências transitivas continuam **nenhuma**.

## Pendências
1. ~~Proprietário escolher a licença do Privora~~: GPL-3.0 (2026-12-12). O porte do PDQ (BSD 3 cláusulas) é compatível. Ao distribuir, entregar o código-fonte.
2. Conferir o texto literal atual do LICENSE da ThreatExchange antes de cada release (texto reproduzido segue o modelo BSD-3 verificado).
3. Se adotar Inno Setup/WiX no futuro, registrar aqui as condições comerciais (ver COST_ANALYSIS.md).
