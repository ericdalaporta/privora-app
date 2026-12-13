# COST_ANALYSIS — Custos e modelos de negócio

Data: 2026-12-11. Câmbio não fixado; valores em US$ convertidos apenas como ordem de grandeza.

## Custo atual do MVP: **R$ 0**
| Item | Custo | Observação |
|---|---|---|
| .NET Framework 4.8.1 / WPF / csc | R$ 0 | Componente do Windows |
| PDQ (porte) | R$ 0 | BSD-3, exige aviso de copyright |
| Instalador próprio | R$ 0 | Código do projeto |
| Hospedagem | R$ 0 | Nenhum servidor; app 100% local |
| Encaminhamentos oficiais | R$ 0 | Serviços gratuitos ao usuário |

## Dependências que podem gerar custo futuro
| Item | Quando | Custo estimado | Fonte |
|---|---|---|---|
| Assinatura de código (Azure Artifact Signing) | Distribuição ampla | US$ 9,99/mês; indivíduos só EUA/Canadá | azure.microsoft.com/pricing/details/artifact-signing [S] |
| Certificado OV | Alternativa fora dos EUA/Canadá | US$ 150–300/ano | learn.microsoft.com code-signing-options [S] |
| Inno Setup licença comercial | Se adotado e houver receita | Pagamento único (pedido, não obrigatório) | jrsoftware.org [S] |
| WiX OSMF | Se adotado com receita | Patrocínio (valor variável) | docs.firegiant.com/wix/osmf [S] |
| Hospedagem de downloads/atualizações | Distribuição pública | R$ 0 (GitHub Releases) a baixo custo | [N] |
| Backend/nuvem (sincronização, monitoramento) | Só com demanda validada | Variável — **não aprovado** | — |
| Assessoria jurídica (modelos, LGPD) | Antes de comercializar | Variável | — |

## Modelos de negócio possíveis (não validados)
- **Freemium**: núcleo local gratuito; recursos pagos (relatórios avançados, backup cifrado, multi-dispositivo).
- **Institucional**: licenças para ONGs, defensorias, escritórios, universidades (gestão de casos assistidos).
- **Parcerias/referência**: só com organizações legítimas; nunca venda de dados.
- **BYOK**: aplicável apenas se houver integração com API paga do próprio usuário (nenhuma no MVP).
- Créditos pré-pagos / assinatura mensal: dependem de serviço em nuvem — fora do MVP.

Princípio: acesso gratuito de desenvolvimento ≠ operação comercial gratuita. Nenhum serviço pago foi ativado.

## Motor visual e provedores (2026-12-12)
| Item | Nível | Custo | Situação |
|---|---|---|---|
| Motor local (SHA, pixels, PDQ, SIFT em C#) | A | R$ 0 | ligado |
| Cache e índice locais | A | R$ 0 (disco e CPU da própria pessoa) | ligado |
| Wikimedia Commons API | A | R$ 0 | BLOCKED (exige rede; ADR-0001) |
| Openverse | A | R$ 0 | UNSUPPORTED (não aceita imagem) |
| Google Cloud Vision Web Detection | C no teste gratuito; D depois | 1.000/mês grátis, depois US$ 3,50/1.000, faturamento obrigatório | Implementado só no auxiliar separado (ADR-0013). Fora do modo estrito R$ 0; só com opção explícita de faturamento. Teto local de 900 tentativas em 32 dias (`VisionBudget`), que não protege outros computadores |
| TinEye API | E | pago | DISABLED |
| SerpApi | B (não verificado) | plano gratuito limitado | POLICY_UNVERIFIED |
| Modelos neurais locais (DINOv2 etc.) | A | R$ 0 em licença; custo de download e de CPU | BLOCKED (download não autorizado) |

O `QuotaManager` impõe orçamento R$ 0: com custo por unidade > 0 e orçamento 0, nada além da cota gratuita é reservado.
Detalhes em `docs/engine/QUOTA_MANAGEMENT.md`. **Nenhum gasto, conta ou faturamento foi ativado.**

## Busca reversa na web (2026-12-12)
- Fluxo assistido no navegador: **R$ 0** (nenhuma conta, chave ou cobrança).
- Alternativas pagas avaliadas e não adotadas: Google Cloud Vision Web Detection (1.000 unidades/mês grátis, depois
  US$ 3,50 por 1.000 e exige faturamento ativo), API do TinEye (pacotes pagos), Yandex Search API (conta Yandex Cloud,
  preço não verificado), SERP APIs (pagas e baseadas em scraping). Fontes em RESEARCH.md §9.
